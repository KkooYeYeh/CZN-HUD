# CZN HUD

Plan routes and track achievements in Chaos Zero Nightmare on Windows x64. The interface is in Korean.

## Choose one download

Open the [releases page](https://github.com/KkooYeYeh/CZN-HUD/releases) and download the ZIP for the features you want. Each edition runs on its own. If a release only updates one standalone edition, the other is available in its previous release.

| Edition | ZIP file | Features |
| --- | --- | --- |
| **CZN HUD** | `CZN.HUD.zip` | Route guidance and achievement tracking in one app |
| **CZN Navi** | `CZN.Navi.zip` | Route guidance without OCR |
| **CZN Achv** | `CZN.Achv.zip` | Achievement tracking and choice history |

Extract the ZIP into a writable folder. Run the matching `.exe`, start the game yourself, and click **실시간 켜기** to enable recognition. Text recognition in HUD and Achv requires Windows Korean OCR.

Click the app name at the top of the window to switch between the confirmed release version and the development build number. The release label is blank until the app can verify its version. See `Version.txt` for installed versions and the Navi and Achv versions included in HUD.

## In the game

- **Routes** — Set your priorities, press **M**, and pan slowly to the right. When **지도 연결 완료** appears, close the map and follow the green route. Open the bottom-right panel to change priorities, then select **적용**.
- **Sortie Mode (출격 모드)** — **기본** targets at least one Enhanced Elite battle per floor. **앵커 우선** prioritizes the remaining Chaos Anchors, then applies your normal route priorities. **수동 설정** lets you set the target for this floor and shows any shortfall. HUD and Navi share counts in the same folder. Counts survive restarts and reset when **팀 편성** is detected. Chaos mode locks **출격 모드** and ignores anchors when planning routes. Your preferred settings return at the next regular sortie.
- **Achievements** — In an unknown area, review previous attempts for each event. **제외** marks a choice saved as not applicable, **재시도** marks a failed dice roll, and **미시도** means no attempt is recorded. When **계속 진행** appears or you move on, review the results and click **결과 저장**. To review early, click **완료 확인**. Click **저장 안 함** to close the review without saving.
- **Dice rolls** — Two matching readings confirm a roll and show **자동**. Unclear rolls stay pending. Choose **주사위 성공**, **실패**, or **대기** to override recognition. **뒤로가기** lets you reselect the choice. A successful roll does not mark an achievement complete.
- **Achievement hotkeys** — While the top panel or a completion notice is visible, press **Tab** to enable the arrow keys and **Enter**. Press **Tab** again to return these keys to the game. The mode turns off when both panels close.
- **Overlay** — Use **LIVE** to toggle recognition. HUD also has **NAVI** and **ACHV** to toggle each feature. The gear opens the main window. The red **X** asks for confirmation before quitting.
- **System tray** — With **트레이로 실행** enabled, the app starts hidden and stays in the tray when you close the window. Use the gear or tray icon to reopen it. Save your results first. Right-clicking the tray icon and selecting **종료** quits immediately.
- **Permissions** — Use the **관리자 권한** switch in the top settings area to restart with or without administrator privileges. The app remembers your choice.

## Updates and backups

Save your results, exit all CZN apps from the system tray and back up the installation folder. When upgrading from an older release without automatic updates or adding another edition, copy only the desired executable into the existing folder. Keep the existing `Data` folder and `update.json`.

- Enable **자동 업데이트** for startup checks or use **지금 확인** to check manually. The app checks installed editions and verifies downloads against the signed manifest.
- HUD and Achv share achievement progress and choice history in the same folder. To move to another PC, exit all editions and copy the whole installation folder, including `Data`.

## Build from source

Use a clean checkout of this commit on Windows x64 with the .NET Framework 4.x compiler and Windows metadata installed. From the repository root, run the following commands in PowerShell. Each command builds one executable in `src/Ready/`.

```powershell
.\src\Source\Build.cmd HUD
.\src\Source\Build.cmd Navi
.\src\Source\Build.cmd Achv
```

Always pass the edition name. The no-argument command runs the internal release workflow, which requires separate test fixtures. The commands above produce local builds with the development placeholder in `Edition.cs`. They do not sign an update or assign an official version.

The source for HUD v2.02.03.0, Navi v2.0.2 and Achv v2.0.3 (development build `2026.12.31.9`) was added after the release tag. Use [this source directory](src/Source/) in the follow-up commit for those versions. The original tag's source archives contain the previous code.
