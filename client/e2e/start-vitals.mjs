// Starts VITALS for the end-to-end tests the way a developer does, with `dotnet run` (the API and, through SpaProxy,
// the Angular dev server on http://localhost:4200), but on data of its own: a new temporary folder holds the SQLite
// database, the attachments, the bulk exports' files, the search index, a secret key made for this run and the home folder
// (data-protection keys, user-secrets), so nothing touches the developer's database, user-secrets or ~/.aspnet. The
// development environment adds the sample data and the admin account. Playwright starts this script and stops it after
// the run; the folder is removed then.
import { spawn, execFileSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { mkdirSync, mkdtempSync, realpathSync, rmSync } from 'node:fs';
import { createServer } from 'node:net';
import { homedir, tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const repo = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');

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

for (const port of [5180, 4200]) {
  if (await inUse(port)) {
    console.error(`Port ${port} is in use. Stop the other VITALS (or whatever uses it) and run the tests again.`);
    process.exit(1);
  }
}

const run = mkdtempSync(join(tmpdir(), 'vitals-e2e-'));
const home = join(run, 'home');
mkdirSync(home);
mkdirSync(join(run, 'attachments'));
mkdirSync(join(run, 'bulk-exports'));

// dotnet may live under the real home folder (~/.dotnet); the app host needs to find it once HOME moves.
const dotnet = realpathSync(execFileSync(process.platform === 'win32' ? 'where' : 'which', ['dotnet'], { encoding: 'utf8' }).split(/\r?\n/)[0]);

const env = {
  ...process.env,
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
  // What the tests rely on, whatever the developer's shell says.
  ASPNETCORE_ENVIRONMENT: 'Development',
  ASPNETCORE_URLS: 'http://localhost:5180',
  Database__Provider: 'Sqlite',
  Seed__SampleData: 'true',
  Seed__AdminPassword: 'Vitals-Admin-1',
  ConnectionStrings__Vitals: `Data Source=${join(run, 'vitals.db')}`,
  Storage__AttachmentsPath: join(run, 'attachments'),
  Storage__BulkExportsPath: join(run, 'bulk-exports'),
  Search__IndexPath: join(run, 'search'),
  Secrets__ActiveKeyId: 'e2e',
  Secrets__Keys__e2e: randomBytes(32).toString('base64'),
};

// dotnet run stays in this script's process group, so Playwright's stop signal (playwright.config.ts,
// gracefulShutdown) reaches it, the API and the Angular dev server that SpaProxy starts.
const app = spawn('dotnet', ['run', '--project', join(repo, 'src', 'Vitals.Api'), '--launch-profile', 'http'], { cwd: repo, env, stdio: 'inherit' });

let stopping = false;
async function stop(code) {
  if (stopping) {
    return;
  }

  stopping = true;
  if (app.exitCode === null && app.signalCode === null) {
    const exited = new Promise((done) => app.once('exit', done));
    app.kill('SIGTERM');
    await Promise.race([exited, new Promise((done) => setTimeout(done, 10_000))]);
    app.kill('SIGKILL');
  }

  // The API and the dev server stop a moment after dotnet run; their folder goes once both ports are free (or after
  // 20 seconds), so nothing writes into it after it is removed.
  for (let i = 0; i < 40 && ((await inUse(5180)) || (await inUse(4200))); i++) {
    await new Promise((done) => setTimeout(done, 500));
  }

  rmSync(run, { recursive: true, force: true });
  process.exit(code);
}

process.on('SIGINT', () => stop(0));
process.on('SIGTERM', () => stop(0));
app.on('exit', (code) => stop(code ?? 1));
