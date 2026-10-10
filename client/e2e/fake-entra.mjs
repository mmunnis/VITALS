// Microsoft Entra ID for the end-to-end tests (the SSO spec, 5): a small OpenID Connect provider on this computer, so a
// run never contacts Microsoft. It answers what VITALS asks Entra (the tenant's metadata, its signing keys, the token
// endpoint, and the connection test's question) and plays Microsoft's sign-in page: a list of people to sign in as, and
// Cancel. Tokens are signed with a key made for the run; the code flow's PKCE check is real.
import { createHash, generateKeyPairSync, randomBytes, sign } from 'node:crypto';
import { createServer } from 'node:http';

/** The tenant and app the tests set up on the Sign-in page. */
export const TENANT_ID = '4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94';
export const OTHER_TENANT_ID = '9e8d7c6b-5a49-4382-a1b0-c9d8e7f6a5b4';
export const CLIENT_ID = '5b7e2c91-0d4a-4f6b-8e13-c2a9f7d6041b';
export const CLIENT_SECRET = 'fake-entra-client-secret';

/** Who can sign in at the fake Microsoft: each person's object ID, email, and tenant. */
export const PEOPLE = [
  { key: 'dana', name: 'Dana Whitfield', email: 'dana.whitfield@riverton.example', oid: '8c1f0e5a-3d27-4b91-a6e4-0f2c7d9b51e8', tid: TENANT_ID },
  { key: 'admin', name: 'Marcus Lee', email: 'marcus.lee@riverton.example', oid: '0d5b7f13-c4e8-4a92-8f61-3b2e9a7c05d4', tid: TENANT_ID },
  { key: 'jamie', name: 'Jamie Ortiz', email: 'jamie.ortiz@riverton.example', oid: '2e7c19b4-5d80-4f3a-b2e6-c4a1f09d8e37', tid: TENANT_ID },
  { key: 'contoso', name: 'Someone at Contoso', email: 'someone@contoso.example', oid: '9b04e6d2-7a1c-4e35-8d9f-51c3a0b7e8f2', tid: OTHER_TENANT_ID },
];

const base64url = (value) => Buffer.from(value).toString('base64url');

function json(response, status, body) {
  response.writeHead(status, { 'Content-Type': 'application/json' });
  response.end(JSON.stringify(body));
}

function escapeHtml(text) {
  return String(text).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);
}

/** Starts the fake on a free port (or `port`), on every local address. Returns its port and how to stop it. */
export async function startFakeEntra(port = 0) {
  const { privateKey, publicKey } = generateKeyPairSync('rsa', { modulusLength: 2048 });
  const jwk = publicKey.export({ format: 'jwk' });
  const codes = new Map();
  let origin = '';

  function token(person, request) {
    const now = Math.floor(Date.now() / 1000);
    const header = { alg: 'RS256', typ: 'JWT', kid: 'fake-entra-key' };
    const payload = {
      iss: `${origin}/${person.tid}/v2.0`,
      aud: request.clientId,
      iat: now,
      nbf: now,
      exp: now + 3600,
      sub: `sub-${person.oid}`,
      oid: person.oid,
      tid: person.tid,
      name: person.name,
      email: person.email,
      preferred_username: person.email,
      nonce: request.nonce,
      ver: '2.0',
    };
    const signed = `${base64url(JSON.stringify(header))}.${base64url(JSON.stringify(payload))}`;
    return `${signed}.${sign('RSA-SHA256', Buffer.from(signed), privateKey).toString('base64url')}`;
  }

  const server = createServer((request, response) => {
    const url = new URL(request.url, origin);
    const [tenant, ...rest] = url.pathname.split('/').filter(Boolean);
    const path = rest.join('/');
    if (tenant !== TENANT_ID && tenant !== OTHER_TENANT_ID) {
      json(response, 400, { error: 'invalid_tenant', error_description: `AADSTS90002: Tenant '${tenant}' not found.`, error_codes: [90002] });
      return;
    }

    if (path === 'v2.0/.well-known/openid-configuration') {
      json(response, 200, {
        issuer: `${origin}/${tenant}/v2.0`,
        authorization_endpoint: `${origin}/${tenant}/oauth2/v2.0/authorize`,
        token_endpoint: `${origin}/${tenant}/oauth2/v2.0/token`,
        jwks_uri: `${origin}/${tenant}/discovery/v2.0/keys`,
        response_types_supported: ['code', 'id_token', 'code id_token'],
        response_modes_supported: ['query', 'fragment', 'form_post'],
        subject_types_supported: ['pairwise'],
        id_token_signing_alg_values_supported: ['RS256'],
        scopes_supported: ['openid', 'profile', 'email'],
        code_challenge_methods_supported: ['S256'],
      });
      return;
    }

    if (path === 'discovery/v2.0/keys') {
      json(response, 200, { keys: [{ kty: 'RSA', use: 'sig', kid: 'fake-entra-key', n: jwk.n, e: jwk.e }] });
      return;
    }

    if (path === 'oauth2/v2.0/authorize') {
      // Microsoft's sign-in page: each person signs in with a link back to VITALS carrying a code; Cancel says access_denied.
      const query = url.searchParams;
      const back = (params) => `${query.get('redirect_uri')}?${new URLSearchParams({ ...params, state: query.get('state') ?? '' })}`;
      const links = PEOPLE.map((person) => {
        const code = randomBytes(18).toString('base64url');
        codes.set(code, { person, clientId: query.get('client_id'), redirectUri: query.get('redirect_uri'), nonce: query.get('nonce'), challenge: query.get('code_challenge') });
        return `<li><a href="${escapeHtml(back({ code }))}">Sign in as ${escapeHtml(person.name)}</a></li>`;
      });
      response.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8' });
      response.end(
        `<!doctype html><html lang="en"><head><meta charset="utf-8"><title>Fake Microsoft sign-in</title></head><body><main><h1>Fake Microsoft sign-in</h1><p>Prompt: ${escapeHtml(query.get('prompt') ?? 'none')}</p><ul>${links.join('')}</ul><p><a href="${escapeHtml(back({ error: 'access_denied', error_description: 'AADSTS65004: User declined.' }))}">Cancel</a></p></main></body></html>`,
      );
      return;
    }

    if (path === 'oauth2/v2.0/token' && request.method === 'POST') {
      let body = '';
      request.on('data', (chunk) => (body += chunk));
      request.on('end', () => {
        const form = new URLSearchParams(body);
        if (form.get('grant_type') === 'client_credentials') {
          const known = form.get('client_id') === CLIENT_ID;
          json(response, known ? 401 : 400, known ? { error: 'invalid_client', error_description: 'AADSTS7000215: Invalid client secret provided.', error_codes: [7000215] } : { error: 'unauthorized_client', error_description: `AADSTS700016: Application with identifier '${form.get('client_id')}' was not found in the directory.`, error_codes: [700016] });
          return;
        }

        const pending = codes.get(form.get('code') ?? '');
        codes.delete(form.get('code') ?? '');
        const verifier = createHash('sha256').update(form.get('code_verifier') ?? '').digest('base64url');
        if (!pending || verifier !== pending.challenge || form.get('client_secret') !== CLIENT_SECRET || form.get('client_id') !== pending.clientId || form.get('redirect_uri') !== pending.redirectUri) {
          json(response, 400, { error: 'invalid_grant', error_description: 'AADSTS70008: The provided authorization code or secret is invalid.' });
          return;
        }

        json(response, 200, { token_type: 'Bearer', scope: 'openid profile email', expires_in: 3600, access_token: 'fake-access-token', id_token: token(pending.person, pending) });
      });
      return;
    }

    response.writeHead(404);
    response.end();
  });

  await new Promise((resolve) => server.listen(port, resolve));
  const listening = server.address().port;
  origin = `http://localhost:${listening}`;
  return {
    port: listening,
    origin,
    close: () =>
      new Promise((resolve) => {
        server.closeAllConnections();
        server.close(() => resolve());
      }),
  };
}
