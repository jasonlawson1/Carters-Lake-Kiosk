# Carters Lake Interactive Game Hub and Engagement Analysis

**Final code submission — December 6, 2026 | SWE 4724 | Team P06-01**

Developed for the U.S. Army Corps of Engineers, Carters Lake Visitor Center, by Kennesaw State University software engineering capstone students. The Windows touchscreen kiosk provides educational Unity games and local visitor-engagement reporting for Rangers. Core operation is designed to work offline.

## Features

- Visitor game selection, game descriptions, screenshots, launch and return to the kiosk.
- Optional post-game name and adult-status questionnaire, with anonymous participation supported.
- Local SQLite session history, scores and leaderboards for supported games.
- Ranger game management, enable/disable controls, leaderboard moderation, analytics and CSV reporting.
- Day, Week, Month, Quarter and Year analytics, including activity, game popularity, individual game details and visitor demographics (Adult, Not Adult, Not Provided). Counts represent sessions, not unique visitors.
- Gameplay outcome tracking: completed, early exit, timeout, crash and unknown. Missing outcome reports are not treated as successful completion.
- Per-game technical incident logging and health warnings; database migration preserves existing gameplay records.

These are implemented launcher capabilities, not a claim that every end-to-end acceptance test has passed. See Known Limitations below.

## Requirements and dependencies

- Windows x64 development computer; target is the sponsor's Windows touchscreen kiosk.
- .NET 10 SDK with Windows desktop/WPF support; Visual Studio with .NET desktop development workload is recommended.
- NuGet access for initial restore; normal kiosk operation is intended to be offline.
- Unity Windows x64 builds for gameplay. Unity Editor is only needed to modify/rebuild games. Use the editor version recorded in each original Unity project's `ProjectSettings/ProjectVersion.txt`; full projects and exact editor versions are not established by this repository snapshot.

| Project | Dependency | Version |
| --- | --- | --- |
| Launcher | Target framework | net10.0-windows |
| Launcher and tests | FlaUI.UIA3 | 5.0.0 |
| Launcher | Microsoft.Data.Sqlite | 10.0.12 |
| Tests | MSTest | 4.5.1 |
| Tests | xunit | 2.9.3 |
| Tests | xunit.runner.visualstudio | 4.0.1 |

The project files are the authoritative dependency declarations.

## Build, run and test

From PowerShell or Command Prompt in the repository root on Windows:

```powershell
dotnet --info
dotnet restore "Capstone UI.csproj"
dotnet build "Capstone UI.csproj" -c Release
dotnet run --project "Capstone UI.csproj"
dotnet test ".\CapstoneUI.Tests" --logger "trx;LogFileName=TestResults.trx"
```

Alternatively, open `Capstone UI.slnx` in a compatible Visual Studio installation and run the launcher project. Use Test Explorer to execute the test suite. The TRX output is normally under the test project's `TestResults` folder.

## Configure and install games

The `game-changes/` directory contains Windows build files and changed Unity source files for A Boating Game, Carters Catch and I Spy Water Safety. These are not necessarily complete Unity source projects or complete runnable builds; verify all companion files before deployment. Obtain any missing original project files or build dependencies through the approved project/sponsor channel.

1. Keep each game's complete Windows build together, including its executable, `_Data` folder, UnityPlayer.dll and any additional dependencies.
2. Copy the game folders to a writable installation directory alongside the launcher (for example `Games/`).
3. Open Ranger Tools using the authorized access procedure supplied separately. Register the games through Game Management using the metadata standards below, verify their executable paths and screenshots, and enable the intended games.
4. Launch each game from the visitor interface and verify return, score/outcome reporting where supported, questionnaire and analytics.

`installedGames.json` is stored beside the launcher executable and contains game metadata. SQLite owns enabled state and technical incident data. New games may require explicit enabling. Relative executable paths resolve against the launcher directory; avoid machine-specific absolute paths in distributed configuration.

Example `installedGames.json` entry (illustrative only; adjust to actual files and register through Ranger Tools to synchronize the database):

```json
[
  {
    "Title": "A Boating Game",
    "Category": "Water Safety",
    "Description": "Educational boating safety game.",
    "ExecutablePath": "Games/A Boating Game/A Boating Game.exe",
    "ImagePath": "Images/DefaultGameMenu.png",
    "ImageList": [],
    "HasScoreboard": true
  }
]
```

## Publish and deploy

Publish outside the source tree to avoid including generated output in later builds:

```powershell
dotnet publish "Capstone UI.csproj" -c Release -r win-x64 --self-contained true -o "..\CartersLake-Release"
```

Copy the complete publish output, required assets, game builds and sanitized game configuration into the release folder. Do not assume the publish command copies external Unity builds or every image. Verify all referenced files exist. Start the published launcher executable from a writable folder, register/enable games as needed, and test on a clean Windows account or separate computer. Verify offline operation and touchscreen behavior on the sponsor kiosk before operational deployment. Self-contained publishing includes the .NET runtime but does not guarantee all OS or Unity prerequisites are installed.

## Data and game reporting

- `kiosk.db`: created alongside the launcher executable at startup. Back up the database with the application closed before upgrading; preserve existing data during migration. Do not distribute operational visitor databases.
- `installedGames.json`: game registry metadata alongside the executable.
- `%LOCALAPPDATA%\KSUGameLauncher\live_score.json`: existing score reporting contract.
- `%LOCALAPPDATA%\KSUGameLauncher\game_result.json`: preferred explicit outcome contract.

Example game result (synthetic):

```json
{"gameId":"example-game","outcome":"completed","score":100}
```

The reader accepts `completed`, `early_exit` and `timeout` as explicit outcomes, and integer scores (including numeric strings). It checks the file's last-write time against launch time to reject stale results. The launcher can also read an outcome from the legacy score file. Nonzero process exit codes are classified as abnormal termination; a normal exit without confirmed outcome is recorded as unknown. A score alone does not establish completion. Developers should write final results before closing the game and test each integration independently. The current reader does not validate game identity in the result payload; do not run concurrent games or unrelated score writers.

## Repository structure

```text
Carters-Lake-Kiosk/
  App.xaml / App.xaml.cs       Application startup
  Capstone UI.csproj           WPF launcher project
  Capstone UI.slnx             Solution
  Views/                       Visitor and Ranger screens
  Models/                      Data and UI models
  Services/                    SQLite, score and result readers
  Images/                      Artwork and screenshots
  CapstoneUI.Tests/            Automated tests
  developer-standards/         Game integration standards and templates
  game-changes/                Game builds and changed Unity files
  docs/                        Development documentation
  .github/                     Pull request template
  README.md
```

## Team and Responsibilities

| Member | Primary ownership |
| --- | --- |
| **Kacy Watkins** | Project lead; architecture, component interfaces, integration, sponsor coordination, and consolidated documentation |
| **Reese Mothershed** | Visitor UI, WPF launcher, dynamic game selection, and post-game screens |
| **Luke Miller** | Unity build audit, launch/return integration, outcome feasibility, and game integration tests |
| **Jason Lawson** | SQLite schema, session lifecycle persistence, analytics queries, and chart data |
| **Jay Jalla** | Ranger authentication/access, game management, Ranger dashboard, and admin workflow tests |

Ownership establishes accountability, not exclusive permission to contribute. Interfaces and integration changes should be coordinated with affected component owners.

## For Future Game Developers

If you are making a new game for the kiosk, start in [`developer-standards/`](developer-standards/). It contains everything needed to connect a game to the kiosk:

| File | Use it to |
| --- | --- |
| [`Leaderboard Score Standard.txt`](developer-standards/Leaderboard%20Score%20Standard.txt) | Step-by-step instructions for sending your game's score to the kiosk leaderboard, with the code to copy at the bottom |
| [`LeaderboardBridge.cs`](developer-standards/LeaderboardBridge.cs) | The script to drop into your Unity project's `Assets` folder (change one line: `GameId`) |
| [`Game Template.csv`](developer-standards/Game%20Template.csv) | The template for describing your game (title, category, description, executable, screenshots) |
| [`How to Fill Out the Game CSV.txt`](developer-standards/How%20to%20Fill%20Out%20the%20Game%20CSV.txt) | Instructions and rules for filling out the CSV, with a completed example |

Hand off your Windows build folder, your filled-out CSV, and 1–4 screenshots together. Examples of these standards applied to existing games are in [`game-changes/`](game-changes/).

## Development Workflow

1. Confirm task ownership and acceptance criteria in Trello.
2. Create a focused feature or fix branch from the latest appropriate base.
3. Implement the change and run relevant tests.
4. Commit with a descriptive message and push the branch to GitHub.
5. Open a pull request using `.github/pull_request_template.md`.
6. Request review from another teammate, particularly for changes to shared interfaces.
7. Resolve feedback and merge approved work into `main`.
8. Update Trello and provide diagrams, screenshots, or test evidence where appropriate.

`main` should represent reviewed, integrated work. Work on local or unmerged branches should be disclosed at team meetings so integration status is visible. Additional workflow guidance is in [`docs/development-workflow.md`](docs/development-workflow.md).

## Testing and release verification

The December 6 development run built successfully (0 errors, 70 warnings) and passed 76 of 77 automated tests. `GameSelection_DefaultList_InitializesCoreGames` failed and was also reproduced on the unchanged baseline. These are historical results, not a fresh run of the final integrated archive.

Manual checks verified demographics using ten sessions (4 Adult, 4 Not Adult, 2 Not Provided), all five reporting periods including empty periods, database migration preserving historical records, and unknown outcome fallback. Re-run the automated suite and record actual results for the final release. Verify each installed game, Ranger workflow, CSV export, restart persistence, privacy, offline operation and touchscreen behavior. Record revision, tester, environment, expected/actual results and evidence; track defects in Trello.

## Security, privacy and ownership

- Use only authorized Ranger access. Do not include real passwords, tokens, visitor data or restricted sponsor files in release artifacts.
- The checked-in `Models/AdminAuth.cs` still contains a hardcoded password comparison. This is a security limitation; replace with sponsor-approved credential management before operational deployment. Do not treat the prototype authentication as production security.
- Names and adult status are optional post-game inputs. Preserve anonymous sessions and follow sponsor-approved retention and leaderboard policies.
- Use synthetic test data. Protect database files and exported CSV reports, and follow sponsor-approved USB and kiosk security procedures.
- Developed for the sponsor as an academic capstone. No standalone license was identified in the inspected archive; confirm ownership and redistribution permissions for sponsor games, artwork and third-party assets before external distribution.

## Known limitations and release checks

- The approved game-health requirement is three incidents within 24 hours. The inspected December archive still uses `DateTime.UtcNow.AddDays(-7)` in `Views/GameSelection.xaml.cs`. Ensure the approved 24-hour correction is included in the final revision and retest the threshold and boundary.
- Updated game build files are present, but final game integration and complete build dependencies have not been independently verified. Some game-side scripts report scores without explicit outcomes; Carters Catch's supplied script uses a Boolean completion field rather than the explicit outcome string contract. Unknown is the correct fallback when no supported outcome is reported.
- The supplied boating score bridge includes a keyboard test reward path; remove or disable development-only scoring helpers in operational builds and verify genuine scores.
- The automated baseline failure described above remains outstanding unless a later verified run demonstrates otherwise.
- Final physical kiosk deployment, authentication approval, and complete release regression evidence remain to be confirmed.

## Submission contents

Include the final launcher source, test project, dependency declarations, sanitized configuration, game integration standards, available Unity source/changed files, complete playable game builds and this README. Include full Unity projects where available (Assets, Packages, ProjectSettings); exclude generated Library, Temp, Logs, obj and personal data. Record the actual release commit and game versions with the submitted package.

