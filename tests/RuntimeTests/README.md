# Offline runtime probe

This development-only BepInEx plugin invokes the production map and icon rendering code inside the actual Unity player. It creates isolated geometry; it never hosts or joins a room. It refuses to run when a game world exists. The map-only edition has no night-vision or player-tuning tests.

Build `RuntimeTests.csproj` after `scripts/Prepare.ps1`. With Big Walk closed, temporarily copy only `BigWalk.Assist.RuntimeTests.dll` beside the installed production plugin in a separate `BepInEx/plugins/BigWalk.Assist.RuntimeTests` folder. Create an output directory with a `.allow-assist-runtime-tests` marker, then put its absolute path in the test plugin folder's `output-path.txt`. The sidecar is necessary because Steam may relaunch the game without inheriting environment variables. An explicit `BIGWALK_ASSIST_TEST_OUTPUT` environment variable also works.

Start Big Walk and wait for `results.json` (normally under 30 seconds). An absent final report is a failed/incomplete run, even if a partial report exists. Every entry's `passed` field must be true. Inspect the bitmap captures for map alignment, a 90-degree map rotation, icons and selected details. Rendering fixtures use the Default layer because the game's lobby renderer excludes layer 31.

The probe temporarily enables background updates and restores the prior value after finishing. Close the test game and remove the test DLL and its sidecar afterwards. The release package must contain neither. Inspect the newest `BepInEx/LogOutput*.log`, since the Steam-relaunched process may use `LogOutput.1.log`.

The 0.3.0 probe additionally checks that the private map renderer has no full-screen features or transparent weather layers, preserves all original renderer instances and feature enabled states, and restores the renderer table on disposal. It captures 20 production arrow instances at five GUI scales and four headings, reads actual framebuffer pixels to check their positions, and saves `arrows.bmp` and `world-map.bmp` for visual review. World-map preview markers and the teammate are explicitly simulated test fixtures.

Passed results here do not establish world transitions, mission-state correctness, M-key room interaction, in-world terrain stability or multiplayer behaviour. Those need separate in-world acceptance.
