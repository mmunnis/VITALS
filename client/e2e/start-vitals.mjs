// Starts VITALS for the end-to-end tests the way a developer does, with `dotnet run` (the API) and `npm start` (the
// Angular dev server, which sends /api to the API), but on data of its own: a new temporary folder holds the SQLite
// database (attachments included), the bulk exports' files, the search index, a secret key made for this run and the
// home folder (data-protection keys, user-secrets), so nothing touches the developer's database, user-secrets or
// ~/.aspnet. The development environment adds the sample data and the admin account. Playwright starts this script and
// stops it after the run; the folder is removed then. The API listens on VITALS_E2E_API_PORT (5180 unless set) and the
// dev server on VITALS_E2E_WEB_PORT (4200 unless set, as playwright.config.ts reads it), so a run can stay clear of a
// VITALS already running on the usual ports.
import { spawn, execFileSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { mkdirSync, mkdtempSync, realpathSync, rmSync } from 'node:fs';
import { createServer } from 'node:net';
import { homedir, tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { startFakeEntra } from './fake-entra.mjs';

const repo = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');

/** A port from the environment, or its default; anything but a whole number from 1024 to 65535 stops the run. */
function portFrom(name, fallback) {
  const value = process.env[name];
  if (value === undefined || value === '') {
    return fallback;
  }

  const port = Number(value);
  if (!Number.isInteger(port) || port < 1024 || port > 65535) {
    console.error(`${name} must be a port number from 1024 to 65535, not "${value}".`);
    process.exit(1);
  }

  return port;
}

const apiPort = portFrom('VITALS_E2E_API_PORT', 5180);
const webPort = portFrom('VITALS_E2E_WEB_PORT', 4200);
if (apiPort === webPort) {
  console.error('VITALS_E2E_API_PORT and VITALS_E2E_WEB_PORT must be different ports.');
  process.exit(1);
}

/** Whether something listens on the port, on IPv4 or IPv6 (localhost may be either). */
async function inUse(port) {
  for (const host of ['127.0.0.1', '::1']) {
    const busy = await new Promise((done) => {
      const probe = createServer()
        .once('error', (error) => done(error.code === 'EADDRINUSE'))
        .once('listening', () => probe.close(() => done(false)))
        .listen(port, host);
    });
    if (busy) {
      return true;
    }
  }

  return false;
}

for (const port of [apiPort, webPort]) {
  if (await inUse(port)) {
    console.error(`Port ${port} is in use. Stop the other VITALS (or whatever uses it), or choose other ports with VITALS_E2E_API_PORT and VITALS_E2E_WEB_PORT, and run the tests again.`);
    process.exit(1);
  }
}

const run = mkdtempSync(join(tmpdir(), 'vitals-e2e-'));
const home = join(run, 'home');
mkdirSync(home);
mkdirSync(join(run, 'bulk-exports'));

// dotnet may live under the real home folder (~/.dotnet); the app host needs to find it once HOME moves.
const dotnet = realpathSync(execFileSync(process.platform === 'win32' ? 'where' : 'which', ['dotnet'], { encoding: 'utf8' }).split(/\r?\n/)[0]);

// The developer's own reminder settings (a real relay, reminders on), sign-in settings (a real Entra tenant) and public
// address never reach the run: configuration wins over the settings pages, so they would send the sample data's digests
// through that relay, or sign in at Microsoft, with links to another server. The tests set these up themselves.
const inherited = Object.fromEntries(Object.entries(process.env).filter(([name]) => !/^(ASPNETCORE_|DOTNET_)?(Reminders(__|:)|Auth(__|:)|PublicAddress$)/i.test(name)));

// Microsoft Entra ID, played by a fake on this computer (e2e/fake-entra.mjs): the run never contacts Microsoft.
const entra = await startFakeEntra();

const env = {
  ...inherited,
  HOME: home,
  USERPROFILE: home,
  APPDATA: join(home, 'AppData'),
  DOTNET_ROOT: process.env.DOTNET_ROOT ?? dirname(dotnet),
  // Packages already restored stay where they are; the run doesn't download them again into its own home.
  NUGET_PACKAGES: process.env.NUGET_PACKAGES ?? join(homedir(), '.nuget', 'packages'),
  DOTNET_CLI_TELEMETRY_OPTOUT: '1',
  // The new home is a first run for the .NET CLI: no welcome text, and no HTTPS development certificate (the run is
  // plain HTTP, and the certificate store is the developer's).
  DOTNET_NOLOGO: '1',
  DOTNET_GENERATE_ASPNET_CERTIFICATE: 'false',
  // No build servers that outlive the run and keep using its home folder.
  MSBUILDDISABLENODEREUSE: '1',
  DOTNET_CLI_USE_MSBUILD_SERVER: '0',
  UseSharedCompilation: 'false',
  // What the tests rely on, whatever the developer's shell says. The dev server's proxy (proxy.conf.mjs) reads the
  // API's address from ASPNETCORE_URLS too.
  ASPNETCORE_ENVIRONMENT: 'Development',
  ASPNETCORE_URLS: `http://localhost:${apiPort}`,
  Database__Provider: 'Sqlite',
  Seed__SampleData: 'true',
  Seed__AdminPassword: 'Vitals-Admin-1',
  ConnectionStrings__Vitals: `Data Source=${join(run, 'vitals.db')}`,
  // The folder attachments were kept in before they moved into the database: none here, and never the developer's.
  Storage__AttachmentsPath: join(run, 'attachments'),
  Storage__BulkExportsPath: join(run, 'bulk-exports'),
  Search__IndexPath: join(run, 'search'),
  Secrets__ActiveKeyId: 'e2e',
  Secrets__Keys__e2e: randomBytes(32).toString('base64'),
  Auth__Entra__Instance: `${entra.origin}/`,
};

// Without a launch profile, so SpaProxy doesn't start a dev server of its own on 4200: this script starts it, on the
// chosen port, once the API listens (by then dotnet run has installed the client's packages when they were missing).
// Both stay in this script's process group, so Playwright's stop signal (playwright.config.ts, gracefulShutdown)
// reaches them as well as this script.
const children = [];
children.push(spawn('dotnet', ['run', '--project', join(repo, 'src', 'Vitals.Api'), '--no-launch-profile'], { cwd: repo, env, stdio: 'inherit' }));

let stopping = false;
async function stop(code) {
  if (stopping) {
    return;
  }

  stopping = true;
  const running = children.filter((child) => child.exitCode === null && child.signalCode === null);
  const exited = Promise.all(running.map((child) => new Promise((done) => child.once('exit', done))));
  for (const child of running) {
    child.kill('SIGTERM');
  }

  await Promise.race([exited, new Promise((done) => setTimeout(done, 10_000))]);
  for (const child of running) {
    child.kill('SIGKILL');
  }

  // The API and the dev server stop a moment after their parents; their folder goes once both ports are free (or after
  // 20 seconds), so nothing writes into it after it is removed.
  for (let i = 0; i < 40 && ((await inUse(apiPort)) || (await inUse(webPort))); i++) {
    await new Promise((done) => setTimeout(done, 500));
  }

  rmSync(run, { recursive: true, force: true });
  await entra.close();
  process.exit(code);
}

process.on('SIGINT', () => stop(0));
process.on('SIGTERM', () => stop(0));
children[0].on('exit', (code) => stop(code ?? 1));

while (!stopping && !(await inUse(apiPort))) {
  await new Promise((done) => setTimeout(done, 500));
}

if (!stopping) {
  const web = spawn('npm', ['start', '--', '--port', String(webPort)], { cwd: join(repo, 'client'), env, stdio: 'inherit' });
  children.push(web);
  web.on('exit', (code) => stop(code ?? 1));
}
