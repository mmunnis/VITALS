// Runs after every production build (npm run build, and so dotnet publish). The API serves the app with a
// Content-Security-Policy that allows no inline scripts and no eval (src/Vitals.Api/Http/SecurityHeaders.cs), so:
// - index.html must have none: no <script> without src, and no event-handler attributes. Angular adds one when it
//   inlines critical CSS (an onload handler), which is why angular.json turns inlineCritical off;
// - no script may build code from text (eval, new Function), which 'self' without 'unsafe-eval' refuses. The rich-text
//   editor (Tiptap and ProseMirror) was checked for this when it was adopted (sub-project 2b); this keeps it so.
import { readFileSync, readdirSync } from 'node:fs';

const folder = new URL('../dist/vitals/browser/', import.meta.url);
const html = readFileSync(new URL('index.html', folder), 'utf8');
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

const evaluating = readdirSync(folder)
  .filter((name) => name.endsWith('.js'))
  .filter((name) => /\bnew Function\(|(?<![\w$.])eval\(/.test(readFileSync(new URL(name, folder), 'utf8')));
if (evaluating.length > 0) {
  console.error(`These scripts build code from text (eval or new Function), which the Content-Security-Policy refuses: ${evaluating.join(', ')}`);
  process.exit(1);
}

console.log('No script uses eval or new Function.');
