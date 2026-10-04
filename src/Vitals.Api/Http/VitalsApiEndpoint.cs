namespace Vitals.Api.Http;

/// <summary>
/// Metadata on the /api/v1 group, so every endpoint under it carries it. A test lists the endpoints and requires it
/// (and an authorization policy) on each, which catches an endpoint mapped on the app beside the group.
/// </summary>
public sealed class VitalsApiEndpoint;
