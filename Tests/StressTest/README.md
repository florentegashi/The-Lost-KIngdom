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
