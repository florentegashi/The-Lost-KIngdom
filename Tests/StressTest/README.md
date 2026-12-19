# Stress test: accounts and cloud saves

Simulates 50, 200 and 500 players who register, log in, save and load at the same time, with the real rules from `Firebase/firestore.rules`.
It also checks that no player can read or change another player's data and that a username never gets two owners.

It only talks to the local Firebase emulators on this computer, never to the real Firebase project. It is not part of the game build.

## Run

Needs Node.js 22 or newer and Java (21 for `firebase-tools` 14, 25 for version 16).

1. Start the emulators from the `Firebase` folder and leave the window open:

   ```
   npx firebase-tools@14 emulators:start --project demo-lostkingdom
   ```

2. In a second window, from the project folder (takes about a minute):

   ```
   node Tests/StressTest/stress-test.mjs
   ```

Other numbers of players can be given, for example `node Tests/StressTest/stress-test.mjs 100 300`.
The last line says whether all checks passed. Stop the emulators with Ctrl+C; their data disappears.

## Reading the numbers

`p50` is the time within which half of the requests were answered, `p95` the time for 95 of 100.
They describe this computer, not Firebase's servers: use them to compare before and after a change. The real project has its own limits (the daily quota of its plan).

## A sample run

On a laptop (Ryzen 5 5500H), against the local emulators. All requests succeeded; the numbers depend on the machine.

| Players at once | Requests | Per second | p50 | p95 | Errors |
|---|---|---|---|---|---|
| 50 | 600 | 49 | 4 ms | 6 ms | 0 |
| 200 | 2400 | 187 | 4 ms | 9 ms | 0 |
| 500 | 6000 | 461 | 10 ms | 105 ms | 0 |

Every player saved five times and loaded exactly their own progress, and about 2,250 attempts to touch another player's data
were refused. In the username race, 500 players asked for 20 names at the same moment and each name went to exactly one player.

The free **Spark** plan has daily quotas (50,000 reads and 20,000 writes) and limits new account creation to 100 per hour from
one IP address, so true production throughput is set by those limits, not by these timings.

## Security

For the attack-side test (account takeover, reading or changing other players' saves, forged data, tokens, enumeration) see
[`../PenTest/REPORT.md`](../PenTest/REPORT.md).
