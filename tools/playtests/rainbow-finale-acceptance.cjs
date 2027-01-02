const fs = require('node:fs'), path = require('node:path'), cp = require('node:child_process');
const args = process.argv.slice(2);
const usage = 'Usage: node tools/playtests/rainbow-finale-acceptance.cjs --build <WebGL directory> --output <evidence directory>';
if (args.includes('--help')) { console.log(usage); process.exit(0); }
if (args.length !== 4 || !args.includes('--build') || !args.includes('--output')) throw Error(usage);
const output = args[args.indexOf('--output') + 1];
const resultFile = path.join(path.resolve(output), 'rainbow-route-result.json');
if (fs.existsSync(resultFile)) throw Error('Use a fresh output directory to avoid stale evidence.');
// Reuse the production-input route and its isolated preview lifecycle.
const run = cp.spawnSync(process.execPath, [path.join(__dirname, 'rainbow-story-route.cjs'), ...args], {
  env: { ...process.env, HUB_TRAVEL: '1' }, stdio: 'inherit', windowsHide: true
});
if (run.error) throw run.error;
if (!fs.existsSync(resultFile)) { console.error('Route did not produce evidence.'); process.exit(run.status || 1); }
const route = JSON.parse(fs.readFileSync(resultFile, 'utf8'));
const required = ['castle-entered', 'relay-exposed', 'boss-hit', 'boss-defeated', 'king-rescued', 'hub-unlocked'];
const missing = required.filter(m => !route.milestones?.includes(m));
const passed = run.status === 0 && route.passed === true && route.bossDefeated === true
  && route.rescueCompleted === true && route.hubUnlocked === true && !missing.length
  && route.hubTravel?.passed === true && route.hubTravel.roads?.length === 9;
const summary = { passed, missing, bossHits: route.bossHits, bossDefeated: route.bossDefeated,
  rescueCompleted: route.rescueCompleted, hubUnlocked: route.hubUnlocked, hubTravel: route.hubTravel,
  limits: 'Uses the existing browser keyboard route. Road selection and availability are checked; locked destinations are not entered. Human feel and controller play remain unverified.' };
fs.writeFileSync(path.join(path.dirname(resultFile), 'rainbow-finale-acceptance.json'), JSON.stringify(summary, null, 2));
console.log(JSON.stringify(summary));
process.exitCode = passed ? 0 : 2;
