// Builds the React UI into the VSIX's WebView folder.
//
// The output lands directly in src/Tootega.Cockpit/WebView/, which the csproj packages as
// content and CockpitWebView serves through a virtual host. That is why there is no copy
// step: the bundle IS the deployed asset.
//
// Usage: node esbuild.mjs [--watch] [--production]
import * as esbuild from 'esbuild';
import * as path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const outDir = path.resolve(here, '..', 'src', 'Tootega.Cockpit', 'WebView');

const watch = process.argv.includes('--watch');
const production = process.argv.includes('--production');

/** @type {import('esbuild').BuildOptions} */
const options = {
  entryPoints: [path.join(here, 'src', 'main.tsx')],
  outfile: path.join(outDir, 'main.js'),
  bundle: true,
  // An IIFE, not a module: the page is served from a virtual host and loads one script
  // tag, so there is nothing to gain from module resolution at runtime.
  format: 'iife',
  platform: 'browser',
  target: ['chrome110'], // WebView2 is evergreen Chromium
  jsx: 'automatic',
  loader: { '.css': 'css' },
  sourcemap: !production,
  minify: production,
  logLevel: 'info',
  define: {
    'process.env.NODE_ENV': production ? '"production"' : '"development"',
  },
};

// The Codex bridge: a standalone Node process, spawned rather than loaded by the page, so it
// lives in its own folder of the VSIX and not under the virtual host. Same source as the base
// repo's (shared/codex/).
/** @type {import('esbuild').BuildOptions} */
const bridge = {
  ...options,
  entryPoints: [path.resolve(here, '..', 'shared', 'codex', 'bridge.ts')],
  outfile: path.resolve(outDir, '..', 'Codex', 'codex-bridge.js'),
  format: 'cjs',
  platform: 'node',
  target: 'node20',
  sourcemap: false,
};

// The ACP bridge: the same idea for the agents that speak the Agent Client Protocol (Antigravity
// CLI, GitHub Copilot CLI). Same source as the base repo's (shared/acp/), in the same folder of
// the VSIX as the Codex one.
/** @type {import('esbuild').BuildOptions} */
const acpBridge = {
  ...bridge,
  entryPoints: [path.resolve(here, '..', 'shared', 'acp', 'bridge.ts')],
  outfile: path.resolve(outDir, '..', 'Codex', 'acp-bridge.js'),
};

const all = [options, bridge, acpBridge];
if (watch) {
  for (const o of all) await (await esbuild.context(o)).watch();
  console.log('[webview] watching…');
} else {
  await Promise.all(all.map((o) => esbuild.build(o)));
  console.log(`[webview] built into ${outDir}`);
}
