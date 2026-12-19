// Stress test of accounts and cloud saves, only against the local Firebase emulators (see README.md).
// Every simulated player follows the game's own requests: name check, sign up, profile with reserved username, load, log in,
// several saves, load, log out. Then players attack each other's data, and many players ask for the same username at once.
// Usage: node stress-test.mjs [players ...]   Default: 50 200 500. Exit code 0 when every check passed.

// Fixed local addresses and a "demo-" project, which Firebase never connects to a real one.
const PROJECT = 'demo-lostkingdom', AUTH = 'http://127.0.0.1:9099/identitytoolkit.googleapis.com/v1/accounts:';
const DB = `projects/${PROJECT}/databases/(default)/documents`, STORE = `http://127.0.0.1:8080/v1/${DB}`;
const SAVES = 5, PASSWORD = 'Passw0rd!Test', TIMEOUT = 15000; // The same time limit as OnlineHttp.
const levels = process.argv.slice(2).length ? process.argv.slice(2).map(Number) : [50, 200, 500];
if (levels.some(n => !Number.isInteger(n) || n < 2 || n > 2000)) { console.error('Give whole numbers of players between 2 and 2000.'); process.exit(2); }

const run = Date.now().toString(36).slice(-5), sleep = ms => new Promise(r => setTimeout(r, ms));
let requests = [], failures = 0;
const check = (ok, what) => { if (!ok) failures++; console.log((ok ? '  PASS ' : '  FAIL ') + what); };

// ---------------- requests, as FirestoreClient and AuthenticationManager send them ----------------
async function call(kind, url, method, body, token) {
  const start = performance.now(); let status = 0, reply = null;
  try {
    const r = await fetch(url, { method, headers: { 'Content-Type': 'application/json', ...(token && { Authorization: 'Bearer ' + token }) }, body: body && JSON.stringify(body), signal: AbortSignal.timeout(TIMEOUT) });
    status = r.status; reply = await r.json().catch(() => null);
  } catch (e) { reply = { error: { status: e.cause?.code || e.name } }; }
  if (kind) requests.push({ kind, ms: performance.now() - start, status, error: reply?.error?.status || reply?.error?.message });
  return { status, body: reply, ok: status >= 200 && status < 300 };
}
const typed = v => typeof v === 'boolean' ? { booleanValue: v } : typeof v === 'string' ? { stringValue: v }
  : typeof v === 'number' ? (Number.isInteger(v) ? { integerValue: String(v) } : { doubleValue: v })
  : Array.isArray(v) ? { arrayValue: { values: v.map(typed) } } : { mapValue: { fields: fields(v) } };
const fields = o => Object.fromEntries(Object.entries(o).map(([k, v]) => [k, typed(v)]));
const serverTime = (...names) => names.map(n => ({ fieldPath: n, setToServerValue: 'REQUEST_TIME' }));

const signUp = (kind, email) => call(kind, AUTH + 'signUp?key=emulator', 'POST', { email, password: PASSWORD, returnSecureToken: true });
const logIn = (kind, email) => call(kind, AUTH + 'signInWithPassword?key=emulator', 'POST', { email, password: PASSWORD, returnSecureToken: true });
const load = (kind, uid, token) => call(kind, `${STORE}/players/${uid}`, 'GET', null, token);
const nameOwner = (kind, name) => call(kind, `${STORE}/usernames/${name.toLowerCase()}`, 'GET');
const commit = (kind, writes, token) => call(kind, STORE + ':commit', 'POST', { writes }, token);
const createProfile = (kind, uid, token, name, device) => commit(kind, [
  { update: { name: `${DB}/players/${uid}`, fields: fields({ ...progress(device, 0), username: name, usernameKey: name.toLowerCase() }) }, updateTransforms: serverTime('createdAt', 'lastSaved'), currentDocument: { exists: false } },
  { update: { name: `${DB}/usernames/${name.toLowerCase()}`, fields: fields({ uid }) }, updateTransforms: serverTime('createdAt'), currentDocument: { exists: false } }], token);
const save = (kind, uid, token, data, version) => commit(kind, [
  { update: { name: `${DB}/players/${uid}`, fields: fields(data) }, updateMask: { fieldPaths: Object.keys(data) }, updateTransforms: serverTime('lastSaved'), currentDocument: version ? { updateTime: version } : { exists: true } }], token);

/** The fields of PlayerDocument after a number of steps; step 0 is a new player, step 3 recovers the first crystal. */
function progress(device, step) {
  const crystal = step >= 3, score = (crystal ? 1000 : 0) + step * 250;
  return {
    schema: 3, journey: step ? 1 : 0, started: step > 0, currentLevel: crystal ? 1 : 0, collectedCrystals: [crystal, false, false], unlockedLevels: crystal ? 2 : 1, kingdomRestored: false,
    puzzleFlags: Array.from({ length: step }, (_, i) => 'MysticForest/puzzle-' + i), discoveredPlaces: Array.from({ length: step * 2 }, (_, i) => 'MysticForest/place-' + i),
    checkpoint: step ? { scene: 'MysticForest', name: 'Old Shrine', objective: 'Find the way through the forest.', x: 12.5 + step, y: 1.25, z: -8.5, yaw: 90.5 } : { scene: '', name: '', objective: '', x: 0, y: 0, z: 0, yaw: 0 },
    score, bestScore: score, achievements: crystal ? ['first-rest', 'crystal-1'] : step ? ['first-rest'] : [],
    settings: { masterVolume: .8, musicVolume: .55, sensitivity: 1, invertY: false }, changedAt: step ? Date.now() : 0, lastDevice: device
  };
}

/** Runs the work for all items, a limited number at a time. */
async function each(items, atOnce, work) {
  const queue = [...items.entries()];
  await Promise.all(Array.from({ length: atOnce }, async () => { for (let e; (e = queue.shift());) await work(e[1], e[0]); }));
}

// ---------------- simulated players ----------------
async function play(level, i) {
  await sleep(Math.random() * 2000);
  const name = `P${level}_${i}_${run}`, email = name + '@example.test', device = `device-${level}-${i}`, player = { name, device, saves: 0 };
  if ((await nameOwner('name check', name)).status !== 404) return player;
  const account = await signUp('sign up', email); if (!account.ok) return player;
  player.uid = account.body.localId; player.token = account.body.idToken;
  if (!(await createProfile('create profile', player.uid, player.token, name, device)).ok) return player;
  if (!(await load('load', player.uid, player.token)).ok) return player;
  const session = await logIn('log in', email); if (!session.ok) return player;
  player.token = session.body.idToken;
  const opened = await load('load', player.uid, player.token); if (!opened.ok) return player;
  let version = opened.body.updateTime, last = 0;
  for (let step = 1; step <= SAVES; step++) {
    await sleep(1200 + Math.random() * 1200); // More often than the game, which waits at least five seconds.
    const r = await save('save', player.uid, player.token, progress(device, step), version);
    if (r.ok) { version = r.body.writeResults[0].updateTime; last = step; player.saves++; }
  }
  const f = (await load('load', player.uid, player.token)).body?.fields;
  player.correct = f?.lastDevice?.stringValue === device && f?.score?.integerValue === String(progress(device, last).score);
  return player; // Logging out sends nothing: the game forgets its token.
}

function table() {
  const at = (sorted, p) => Math.round(sorted[Math.min(sorted.length - 1, Math.ceil(sorted.length * p) - 1)]);
  const groups = new Map(); for (const r of requests) { if (!groups.has(r.kind)) groups.set(r.kind, []); groups.get(r.kind).push(r); } groups.set('all', requests);
  let errors = 0;
  console.log('  request          count   p50 ms   p95 ms   max ms   errors');
  for (const [kind, list] of groups) {
    const ms = list.map(r => r.ms).sort((a, b) => a - b), bad = list.filter(r => r.status !== 200 && !(r.kind === 'name check' && r.status === 404)); errors = bad.length;
    console.log('  ' + kind.padEnd(15) + [list.length, at(ms, .5), at(ms, .95), Math.round(ms.at(-1)), bad.length].map(n => String(n).padStart(9)).join('').slice(1) + (bad.length ? '   ' + [...new Set(bad.map(r => r.status + ' ' + r.error))].join(', ') : ''));
  }
  return errors;
}

async function stress(level) {
  requests = []; const start = performance.now();
  const players = await Promise.all(Array.from({ length: level }, (_, i) => play(level, i))), seconds = (performance.now() - start) / 1000;
  console.log(`\n${level} players at the same time: ${requests.length} requests in ${seconds.toFixed(1)} s (${Math.round(requests.length / seconds)} per second)`);
  check(table() === 0, 'no request failed');
  check(players.every(p => p.saves === SAVES && p.correct), 'every player saved ' + SAVES + ' times and loaded exactly their own progress');

  const ready = players.filter(p => p.token && p.saves); let attempts = 0, allowed = 0, damaged = 0;
  await each(ready, 40, async (p, i) => {
    const other = ready[(i + 1) % ready.length]; if (other === p) return;
    const replies = await Promise.all([load(null, other.uid, p.token), save(null, other.uid, p.token, progress('intruder', 5)),
      commit(null, [{ update: { name: `${DB}/usernames/${other.name.toLowerCase()}`, fields: fields({ uid: p.uid }) } }], p.token)]);
    for (const r of replies) { attempts++; if (r.status !== 403) allowed++; }
  });
  // "owner" is the emulator's administrator and ignores the rules.
  await each(ready, 40, async p => {
    const [doc, name] = await Promise.all([load(null, p.uid, 'owner'), nameOwner(null, p.name)]);
    if (doc.body?.fields?.lastDevice?.stringValue !== p.device || name.body?.fields?.uid?.stringValue !== p.uid) damaged++;
  });
  check(attempts > 0 && allowed === 0 && damaged === 0, `${attempts} attempts to read, change or take over another player's data were refused`);
}

/** 500 players ask for 20 names at the same moment, some in capital letters. */
async function usernameRace() {
  const names = 20, players = [];
  await each(Array.from({ length: 500 }), 50, async (_, i) => { const r = await signUp(null, `race${i}_${run}@example.test`); players.push({ i, uid: r.body?.localId, token: r.body?.idToken }); });
  await Promise.all(players.map(async p => {
    const name = `Race${p.i % names}_${run}`;
    p.won = (await createProfile(null, p.uid, p.token, p.i % 3 ? name : name.toUpperCase(), 'race')).ok;
  }));
  let wrong = 0, leftovers = 0;
  for (let n = 0; n < names; n++) {
    const winners = players.filter(p => p.i % names === n && p.won), owner = (await nameOwner(null, `Race${n}_${run}`)).body?.fields?.uid?.stringValue;
    if (winners.length !== 1 || winners[0].uid !== owner) wrong++;
  }
  await each(players.filter(p => !p.won), 40, async p => { if ((await load(null, p.uid, 'owner')).status !== 404) leftovers++; });
  console.log('\n500 players ask for 20 usernames at the same time');
  check(wrong === 0, 'every username went to exactly one player');
  check(leftovers === 0, 'nobody who lost a username was left with a profile');
}

// ---------------- run ----------------
for (const url of ['http://127.0.0.1:9099/', 'http://127.0.0.1:8080/']) {
  try { await fetch(url, { signal: AbortSignal.timeout(3000) }); } catch { console.error('No emulator at ' + url + ' Start the emulators first, see README.md.'); process.exit(2); }
}
// The first requests after a start are slow for every server; they are not measured.
await each(Array.from({ length: 150 }), 30, async (_, i) => { const r = await signUp(null, `warm${i}_${run}@example.test`); if (r.ok) { await createProfile(null, r.body.localId, r.body.idToken, `Warm${i}_${run}`, 'warm'); await load(null, r.body.localId, r.body.idToken); } });
for (const level of levels) { await stress(level); await sleep(1000); }
await usernameRace();
console.log(failures ? `\nRESULT: ${failures} checks failed` : '\nRESULT: all checks passed');
process.exit(failures ? 1 : 0);
