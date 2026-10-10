using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Vitals.Api.Hosting;
using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Data.Settings;

namespace Vitals.Api.Auth;

public static class AuthSetup
{
    public const string AuthCookieName = "VITALS.Auth";
    public const string AntiforgeryCookieName = "VITALS.Antiforgery";
    public const int MaxFailedSignIns = 5;
    public const int MinPasswordLength = 12;
    public static readonly TimeSpan LockoutLength = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan SessionLength = TimeSpan.FromHours(8);

    /// <summary>
    /// Local accounts with ASP.NET Core Identity, the sign-in cookie, the roles' policies, antiforgery and the signed-in
    /// <see cref="ICurrentUser"/> (spec 5 and 6). Call before <see cref="DatabaseSetup.AddVitalsDatabase"/>.
    /// </summary>
    public static WebApplicationBuilder AddVitalsAuth(this WebApplicationBuilder builder)
    {
        // A configured Auth:Mode that isn't a mode stops startup; a valid one wins over the Sign-in page.
        _ = SignInSettingsService.ConfiguredMode(builder.Configuration);

        var services = builder.Services;

        // Development may run over plain HTTP (the http launch profile); everywhere else cookies are HTTPS-only.
        var secure = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;

        services.AddHttpContextAccessor();
        services.AddSingleton<ICurrentUser, HttpCurrentUser>();

        // Microsoft Entra ID, reached from the server (the tests put a fake provider in its place).
        services.TryAddSingleton(_ => new EntraBackchannel(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) }));
        services.AddScoped<EntraConnectionTest>();

        services.AddIdentityCore<VitalsUser>(options =>
            {
                options.Password.RequiredLength = MinPasswordLength;
                options.Stores.MaxLengthForKeys = ColumnLengths.IdentityKey;
                options.Lockout.MaxFailedAccessAttempts = MaxFailedSignIns;
                options.Lockout.DefaultLockoutTimeSpan = LockoutLength;
                options.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<VitalsDbContext>()
            .AddSignInManager<VitalsSignInManager>()
            .AddClaimsPrincipalFactory<VitalsClaimsPrincipalFactory>()
            .AddDefaultTokenProviders();

        // Made once, when first asked for (at startup, see StartupWork), by the same hasher the users' passwords use.
        services.AddSingleton(provider =>
        {
            using var scope = provider.CreateScope();
            return new DummyPasswordCheck(scope.ServiceProvider.GetRequiredService<IPasswordHasher<VitalsUser>>());
        });

        // The cookie is checked against the database on every request: a deactivated user, a reset password or
        // changed roles take effect on the user's next request.
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);

        // Identity's cookie schemes: the application cookie, plus the ones Identity signs out of when a cookie is rejected.
        var authentication = services.AddAuthentication(IdentityConstants.ApplicationScheme);
        authentication.AddIdentityCookies();

        // Microsoft Entra ID over OpenID Connect, its options built from the Sign-in page's settings (and rebuilt when they
        // change, without a restart).
        authentication.AddOpenIdConnect(EntraSignIn.Scheme, "Microsoft", _ => { });
        services.AddSingleton<EntraSettingsCache>();
        services.AddSingleton<IConfigureOptions<OpenIdConnectOptions>, EntraOpenIdOptions>();
        services.AddScoped<EntraEvents>();
        services.AddScoped<MicrosoftSignIn>();
        services.AddSingleton<SignInLog>();
        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = AuthCookieName;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = secure;
            options.ExpireTimeSpan = SessionLength;
            options.SlidingExpiration = true;

            // An API answers 401 and 403; it never redirects to a sign-in page.
            options.Events.OnRedirectToLogin = context => StatusAsync(context.Response, StatusCodes.Status401Unauthorized);
            options.Events.OnRedirectToAccessDenied = context => StatusAsync(context.Response, StatusCodes.Status403Forbidden);
        });

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.CanRead, policy => policy.RequireRole(Roles.Reader, Roles.Editor, Roles.Administrator))
            .AddPolicy(Policies.CanEdit, policy => policy.RequireRole(Roles.Editor, Roles.Administrator))
            .AddPolicy(Policies.CanAdminister, policy => policy.RequireRole(Roles.Administrator));

        services.AddAntiforgery(options =>
        {
            // The token travels in the header only (spec 5). Never read it from a form: that would parse a whole upload
            // before the token is checked.
            options.HeaderName = AntiforgeryTokens.HeaderName;
            options.SuppressReadingTokenFromFormBody = true;
            options.Cookie.Name = AntiforgeryCookieName;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = secure;
        });

        // The keys behind the cookies and tokens, shared by every server.
        return builder.AddVitalsDataProtection();
    }

    private static Task StatusAsync(HttpResponse response, int statusCode)
    {
        response.StatusCode = statusCode;
        return Task.CompletedTask;
    }
}
