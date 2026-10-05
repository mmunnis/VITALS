// Generates the API's TypeScript types (src/app/api/schema.d.ts) from the OpenAPI document that every `dotnet build`
// of the API writes to artifacts/openapi/Vitals.Api.json. With --check it changes nothing and fails when the committed
// file is out of date, so CI can tell that someone changed the API without regenerating the client's types.
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import openapiTS, { astToString, COMMENT_HEADER } from 'openapi-typescript';

const source = new URL('../../artifacts/openapi/Vitals.Api.json', import.meta.url);
const target = new URL('../src/app/api/schema.d.ts', import.meta.url);

if (!existsSync(source)) {
  console.error(`${fileURLToPath(source)} is missing. Build the API first: dotnet build Vitals.slnx`);
  process.exit(1);
}

const generated = COMMENT_HEADER + astToString(await openapiTS(source, { silent: true }));

if (process.argv.includes('--check')) {
  // Git may check the file out with CRLF line endings (Windows, core.autocrlf); the content is what has to match.
  const committed = (existsSync(target) ? readFileSync(target, 'utf8') : '').replaceAll('\r\n', '\n');
  if (committed !== generated) {
    console.error('src/app/api/schema.d.ts is out of date with the API. Run: npm run generate:api');
    process.exit(1);
  }

  console.log('src/app/api/schema.d.ts matches the API.');
} else {
  writeFileSync(target, generated, 'utf8');
  console.log(`Wrote ${fileURLToPath(target)}`);
}
