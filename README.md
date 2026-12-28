# Chaos Navigation

A route planner and achievement tracker for Chaos Zero Nightmare on Windows x64.

[Download the latest release](https://github.com/KkooYeYeh/ChaosNavigation/releases/latest)

Download the **ChaosNavigation** ZIP under **Assets** and extract it. Both editions and their Korean HTML guides are included. Run one of these applications:

- **Chaos Achievements.exe** (Full Edition) — Plan routes, track Season 6 achievements, and record choices in unknown areas. Text recognition requires Korean OCR.
- **Chaos Navigation.exe** (Route Edition) — Plan routes without achievement tracking or OCR.

Both editions support Sortie Mode, which prioritizes routes through at least one Chaos Anchor per floor when possible.

Use **Achievements Update.exe** to apply a shared `.cnlist` catalog to the Full Edition.

## Game overlay

When the game is in the foreground, use the controls in the top-left corner.

- **LIVE** toggles real-time recognition. The optional warning toggle only skips the prompt when you start recognition from the overlay.
- **NAVI** and **ACHV** toggle navigation and achievement tracking in the Full Edition. The Route Edition has only **X**, the gear, and **LIVE**.
- The **gear** opens the main window. The red **X** asks for confirmation before quitting the app.

Enable **트레이로 실행** (Start in tray) to start with the main window hidden. Closing the window then leaves the app running. Click the tray icon or the gear to reopen it.

## Upgrading to 1.0.9

Quit both editions and close Achievements Update before extracting the ZIP into your existing folder. If an edition is running in the tray, use the red **X** in the overlay or turn off **트레이로 실행** and close the main window. Keep your existing data folders in place.

- On first launch, any of the three programs can copy your progress and settings from `통합판 데이터` and `전용판 데이터` into a shared `Data` folder. It then moves the original folders into `backup` next to the executables.
- If `Data` already exists, the programs keep its contents and move any remaining legacy folders to `backup` without merging them.
- New installations use `Data` and do not create `backup` unless a legacy folder is present.

Keep `Data` when updating or moving to another PC.
