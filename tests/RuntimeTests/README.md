# Offline runtime probe

This development-only BepInEx plugin invokes production minimap, night-vision and tuning code inside the actual Unity player. It creates isolated geometry and a new tuning object; it never hosts or joins a room. It refuses to run when a game world exists.

Build `RuntimeTests.csproj` after `scripts/Prepare.ps1`. With Big Walk closed, temporarily copy only `BigWalk.Assist.RuntimeTests.dll` beside the installed production plugin in a separate `BepInEx/plugins/BigWalk.Assist.RuntimeTests` folder. Create an output directory with a `.allow-assist-runtime-tests` marker, then put its absolute path in the test plugin folder's `output-path.txt`. The sidecar is necessary because Steam may relaunch the game without inheriting environment variables. An explicit `BIGWALK_ASSIST_TEST_OUTPUT` environment variable also works.

Start Big Walk and wait for `results.json` (normally under 30 seconds). An absent final report is a failed/incomplete run, even if a partial report exists. Every entry's `passed` field must be true. Inspect the bitmap captures for map alignment, a 90-degree map rotation, and night-vision restoration. Rendering fixtures use the Default layer because the game's lobby renderer excludes layer 31.

The probe temporarily enables background updates and restores the prior value after finishing. Close the test game and remove the test DLL and its sidecar afterwards. The release package must contain neither. Inspect the newest `BepInEx/LogOutput*.log`, since the Steam-relaunched process may use `LogOutput.1.log`.

Passed results here do not establish actual player movement, world transitions, mission-state correctness, or multiplayer behaviour. Those need separate in-world acceptance.
