# CZN HUD

Plan routes and track achievements in Chaos Zero Nightmare on Windows x64. The interface and offline guides are in Korean.

## Choose one download

Open the [releases page](https://github.com/KkooYeYeh/CZN-HUD/releases) and download the ZIP for the features you want. Each edition runs on its own. If a release only updates one standalone edition, the other is available in its previous release.

| Edition | ZIP prefix | Features |
| --- | --- | --- |
| **CZN HUD** | `CZN-HUD_` | Route guidance and achievement tracking in one app |
| **CZN Navi** | `CZN-Navi_v` | Route guidance without OCR |
| **CZN Achv** | `CZN-Achv_v` | Achievement tracking and choice history |

Extract the ZIP into a writable folder. Run the matching `.exe`, start the game yourself, and click **실시간 켜기** to enable recognition. Text recognition in HUD and Achv requires Windows Korean OCR. If it is missing, use **한국어 OCR 설치**.

Navi and Achv have independent versions. HUD lists both under **사용 방법**. The combined download `CZN-HUD_2000120002.zip` includes Navi 2.0.1 and Achv 2.0.2.

## In the game

- **Routes** — Set your priorities, press **M**, and pan slowly to the right. When **지도 연결 완료** appears, close the map and follow the green route. Open the bottom-right panel to change priorities, then select **적용**.
- **Sortie Mode (출격 모드)** — **기본** aims for at least one Chaos Anchor per floor. **앵커 우선** also breaks ties in favor of more anchors until you reach three across floors. At three, normal priorities resume. **수동 설정** sets a target of 0–3 for this floor and shows any shortfall. HUD and Navi share your counts in the same folder. Counts survive restarts. Detecting **전투원 편성** or **팀 편성** clears the previous map and resets anchor counts. Chaos mode locks **출격 모드** and ignores anchors when planning routes. Your preferred settings return at the next regular sortie.
- **Achievements** — In an unknown area, review previous attempts for each event. **제외** marks a choice saved as not applicable, **재시도** marks a failed dice roll, and **미시도** means no attempt is recorded. When **계속 진행** appears or you move on, review the results and click **결과 저장**. To review early, click **완료 확인**. Click **저장 안 함** to close the review without saving.
- **Dice rolls** — Two matching readings confirm a roll and show **자동**. Unclear rolls stay pending. Choose **주사위 성공**, **실패**, or **대기** to override recognition. **뒤로가기** lets you reselect the choice. A successful roll does not mark an achievement complete.
- **Achievement hotkeys** — While the top panel or a completion notice is visible, press **Tab** to enable the arrow keys and **Enter**. Press **Tab** again to return these keys to the game. The mode turns off when both panels close.
- **Overlay** — Use **LIVE** to toggle recognition. HUD also has **NAVI** and **ACHV** to toggle each feature. The gear opens the main window. The red **X** asks for confirmation before quitting.
- **System tray** — With **트레이로 실행** enabled, the app starts hidden and stays in the tray when you close the window. Use the gear or tray icon to reopen it. Save your results first. Right-clicking the tray icon and selecting **종료** quits immediately.
- **Permissions** — If hotkeys fail while the game runs as administrator, use the padlock in HUD or Achv to restart with matching privileges. The **관리자 권한** switch in the achievements tab lets you switch back. Navi uses standard permissions.

## Updates and backups

Quit all running editions, including apps in the tray, and close the catalog updater. Extract the new ZIP into the existing folder. Back up and keep **Data** to preserve progress and settings. When upgrading from Chaos Navigation, launch the newly named executable.

- HUD and Achv share achievement progress and choice history when installed in the same folder. Open **도전과제 관리 → 기록 폴더 열기** to find the current season’s records. Use the included **Achievements Update.exe** to apply a shared `.cnlist` catalog while both apps are closed.
- On first launch, older folders named `통합판 데이터` and `전용판 데이터` are copied into `Data` and moved to `backup`. If `Data` already exists, it is preserved and the original folders are backed up without merging.
- To move to another PC, quit the app and copy the entire folder, including `Data`.

## Build from source

Run these commands in PowerShell from the repository root on Windows x64 with the .NET Framework compiler and Windows metadata installed.

```powershell
.\src\Build.ps1 -edition full -dest .\out
.\src\Build.ps1 -edition route -dest .\out
.\src\Build.ps1 -edition achv -dest .\out
.\src\BuildUpdater.ps1 -dest .\out
```
