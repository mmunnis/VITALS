// The Angular dev server (npm start, started by the API's SpaProxy under dotnet run) sends /api to the API, so the
// browser sees one origin and the sign-in and antiforgery cookies work as they do in production. dotnet run passes
// the API's addresses in ASPNETCORE_URLS; the plain-HTTP one is used, because Development does not redirect to HTTPS
// and the cookies are then not Secure (a wildcard address such as http://+:5180 is reached as localhost). Started on its
// own, the dev server assumes the API's http launch profile.
const target =
  (process.env['ASPNETCORE_URLS'] ?? '')
    .split(';')
    .map((url) => url.trim().replace(/\/\/(\+|\*|0\.0\.0\.0|\[::\])(?=[:/]|$)/, '//localhost'))
    .find((url) => url.startsWith('http://')) ?? 'http://localhost:5180';

// Microsoft sends the browser back to /signin-oidc (sub-project 6), which the API answers too.
export default {
  '/api': {
    target,
    secure: false,
  },
  '/signin-oidc': {
    target,
    secure: false,
  },
};
