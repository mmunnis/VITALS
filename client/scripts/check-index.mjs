// Runs after every production build (npm run build, and so dotnet publish). The API serves the app with a
// Content-Security-Policy that allows no inline scripts (src/Vitals.Api/Http/SecurityHeaders.cs), so index.html must
// have none: no <script> without src, and no event-handler attributes. Angular adds one when it inlines critical CSS
// (an onload handler), which is why angular.json turns inlineCritical off.
import { readFileSync } from 'node:fs';

const file = new URL('../dist/vitals/browser/index.html', import.meta.url);
const html = readFileSync(file, 'utf8');
const problems = [];
for (const tag of html.match(/<script\b[^>]*>/gi) ?? []) {
  if (!/\ssrc=/i.test(tag)) {
    problems.push(`an inline script: ${tag}`);
  }
}

for (const handler of html.match(/\son[a-z]+\s*=/gi) ?? []) {
  problems.push(`an event-handler attribute:${handler}`);
}

if (problems.length > 0) {
  console.error(`dist/vitals/browser/index.html would break the app's Content-Security-Policy. It has ${problems.join('; ')}`);
  process.exit(1);
}

console.log('index.html has no inline scripts or event handlers.');
