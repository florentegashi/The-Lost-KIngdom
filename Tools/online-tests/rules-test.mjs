// Tests Firebase/firestore.rules against the local emulators (never a real project).
// Start them first from the Firebase folder: firebase emulators:start --project demo-lostkingdom
// Then: node Tools/online-tests/rules-test.mjs
const AUTH = 'http://127.0.0.1:9099/identitytoolkit.googleapis.com/v1/accounts:', P = 'demo-lostkingdom';
const DB = `projects/${P}/databases/(default)/documents`, FS = `http://127.0.0.1:8080/v1/${DB}`;
const run = Date.now().toString(36).slice(-6);
let pass = 0, fail = 0;
const check = (ok, what, extra = '') => { ok ? pass++ : fail++; console.log((ok ? 'PASS ' : 'FAIL ') + what + (ok ? '' : ' ' + extra)); };

const enc = v => v === null ? { nullValue: null } : typeof v === 'boolean' ? { booleanValue: v } : typeof v === 'string' ? { stringValue: v }
  : typeof v === 'number' ? (Number.isInteger(v) ? { integerValue: String(v) } : { doubleValue: v })
  : Array.isArray(v) ? { arrayValue: { values: v.map(enc) } } : { mapValue: { fields: fields(v) } };
const fields = o => Object.fromEntries(Object.entries(o).map(([k, v]) => [k, enc(v)]));
const call = async (url, method, body, token) => {
  const r = await fetch(url, { method, headers: { 'Content-Type': 'application/json', ...(token && { Authorization: 'Bearer ' + token }) }, body: body && JSON.stringify(body) });
  return { status: r.status, body: await r.json().catch(() => null) };
};
const signUp = async n => { const r = await call(AUTH + 'signUp?key=x', 'POST', { email: `${n}_${run}@example.test`, password: 'Passw0rdTest', returnSecureToken: true }); return { uid: r.body.localId, token: r.body.idToken }; };
const st = (...f) => f.map(p => ({ fieldPath: p, setToServerValue: 'REQUEST_TIME' }));
const fresh = { schema: 3, journey: 0, started: false, currentLevel: 0, collectedCrystals: [false, false, false], unlockedLevels: 1, kingdomRestored: false, puzzleFlags: [], discoveredPlaces: [],
  checkpoint: { scene: '', name: '', objective: '', x: 0, y: 0, z: 0, yaw: 0 }, score: 0, bestScore: 0, achievements: [], settings: { masterVolume: .8, musicVolume: .55, sensitivity: 1, invertY: false }, changedAt: 0, lastDevice: 'test' };
const commit = (writes, token) => call(FS + ':commit', 'POST', { writes }, token);
const profile = (uid, name, over = {}) => ({ update: { name: `${DB}/players/${uid}`, fields: fields({ ...fresh, username: name, usernameKey: name.toLowerCase(), ...over }) }, updateTransforms: st('createdAt', 'lastSaved'), currentDocument: { exists: false } });
const reserve = (uid, key, extra = {}) => ({ update: { name: `${DB}/usernames/${key}`, fields: fields({ uid, ...extra }) }, updateTransforms: st('createdAt'), currentDocument: { exists: false } });
const create = (u, name, over) => commit([profile(u.uid, name, over), reserve(u.uid, name.toLowerCase())], u.token);
const save = (uid, over, token, transforms = st('lastSaved')) => commit([{ update: { name: `${DB}/players/${uid}`, fields: fields(over) }, updateMask: { fieldPaths: Object.keys(over) }, updateTransforms: transforms, currentDocument: { exists: true } }], token);
const pause = () => new Promise(r => setTimeout(r, 1100));
const denied = r => r.status === 403;

const [a, b, c, d] = await Promise.all(['a', 'b', 'c', 'd'].map(signUp));
check(new Set([a.uid, b.uid, c.uid, d.uid]).size === 4, 'accounts receive different Player IDs');
const A = 'Alba_' + run, B = 'Besa_' + run;

check(denied(await create(a, 'ab')), 'a too short username is refused');
check(denied(await create(a, A, { unlockedLevels: 3 })), 'a new profile cannot start with levels unlocked');
check(denied(await commit([profile(a.uid, A)], a.token)), 'a profile without its username reservation is refused');
check(denied(await commit([reserve(a.uid, A.toLowerCase())], a.token)), 'a username reservation without its profile is refused');
check(denied(await commit([profile(a.uid, A), reserve(a.uid, A.toLowerCase()), reserve(a.uid, 'extra_' + run)], a.token)), 'one account cannot reserve two usernames');
let r = await create(a, A); check(r.status === 200, 'player A registers', JSON.stringify(r.body));
r = await create(b, B); check(r.status === 200, 'player B registers', JSON.stringify(r.body));
r = await create(c, A.toUpperCase()); check(r.status !== 200, 'a username that differs only in upper and lower case is refused');
const race = 'Race_' + run, results = await Promise.all([create(c, race), create(d, race)]);
check(results.filter(x => x.status === 200).length === 1, 'two accounts asking for one username at the same time: exactly one gets it', results.map(x => x.status).join());

check((await call(`${FS}/players/${a.uid}`, 'GET', null, a.token)).status === 200, 'A reads their own progress');
check(denied(await call(`${FS}/players/${a.uid}`, 'GET', null, b.token)), "B cannot read A's progress");
check(denied(await call(`${FS}/players/${a.uid}`, 'GET')), "someone without an account cannot read A's progress");
check(denied(await call(`${FS}/players`, 'GET', null, a.token)), 'nobody can list the players');
check(denied(await call(`${FS}/usernames`, 'GET', null, a.token)), 'nobody can list the usernames');
await pause();
const good = { collectedCrystals: [true, false, false], unlockedLevels: 2, currentLevel: 1, score: 1000, bestScore: 1000, achievements: ['crystal-1'], started: true, journey: 1 };
check(denied(await save(a.uid, good, b.token)), "B cannot change A's progress");
check(denied(await save(a.uid, good)), "someone without an account cannot change A's progress");
r = await save(a.uid, good, a.token); check(r.status === 200, 'A saves a collected crystal', JSON.stringify(r.body));
check(denied(await save(a.uid, { score: 900 }, a.token)), 'saves less than a second apart are refused');
r = await call(`${FS}/players/${b.uid}`, 'GET', null, b.token);
check(r.body.fields.collectedCrystals.arrayValue.values.every(v => !v.booleanValue) && r.body.fields.unlockedLevels.integerValue === '1', "B's crystals and levels are untouched by A's save");
await pause();
for (const [over, what] of [
  [{ unlockedLevels: 1, currentLevel: 0, collectedCrystals: [false, false, false] }, 'unlocked levels cannot shrink'],
  [{ username: 'Other_' + run }, 'the username cannot be changed'],
  [{ achievements: [] }, 'achievements cannot be removed'],
  [{ achievements: ['crystal-1', 'cheater'] }, 'unknown achievements are refused'],
  [{ score: 999999, bestScore: 999999 }, 'an impossible score is refused'],
  [{ score: 'many' }, 'a score that is not a number is refused'],
  [{ collectedCrystals: [true, false, true] }, 'crystal 3 without level 3 is refused'],
  [{ kingdomRestored: true }, 'finishing the game without the last crystal is refused'],
  [{ currentLevel: 2 }, 'playing a locked level is refused'],
  [{ isAdmin: true }, 'unknown fields are refused'],
]) check(denied(await save(a.uid, over, a.token)), what);
check(denied(await save(a.uid, { score: 1 }, a.token, [])), 'the save time must come from the server');
check(denied(await commit([{ delete: `${DB}/players/${a.uid}` }], a.token)), 'a player document cannot be deleted by the game');
check(denied(await commit([{ delete: `${DB}/usernames/${A.toLowerCase()}` }], a.token)), 'a username reservation cannot be deleted');
check(denied(await commit([{ update: { name: `${DB}/usernames/${A.toLowerCase()}`, fields: fields({ uid: b.uid }) } }], b.token)), 'a username cannot be taken over');
check(denied(await commit([{ update: { name: `${DB}/anything/x`, fields: fields({ x: 1 }) } }], a.token)), 'every other collection is closed');

// Two players saving at the same time, ten rounds: every save arrives, and neither document ever shows the other's values.
let both = true;
for (let i = 1; i <= 10; i++) {
  await pause();
  const [x, y] = await Promise.all([save(a.uid, { score: 1000 + i, bestScore: 1000 + i }, a.token), save(b.uid, { score: i, bestScore: i }, b.token)]);
  const [p, q] = await Promise.all([a, b].map(u => call(`${FS}/players/${u.uid}`, 'GET', null, u.token)));
  both &&= x.status === 200 && y.status === 200 && p.body.fields.score.integerValue === String(1000 + i) && q.body.fields.score.integerValue === String(i)
    && p.body.fields.unlockedLevels.integerValue === '2' && q.body.fields.unlockedLevels.integerValue === '1';
}
check(both, 'two players save at the same time ten times without affecting each other');
console.log(`RESULT ${pass} passed, ${fail} failed`);
process.exit(fail ? 1 : 0);
