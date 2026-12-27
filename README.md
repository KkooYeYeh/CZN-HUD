# Chaos Navigation

A route planner and achievement tracker for Chaos Zero Nightmare on Windows x64.

[Download the latest release](https://github.com/KkooYeYeh/ChaosNavigation/releases/latest)

Download the **ChaosNavigation** ZIP under **Assets** and extract it. Both editions and their Korean HTML guides are included. Run one of these applications:

- **Chaos Achievements.exe** (Full Edition) — Plan routes, track Season 6 achievements, and record choices in unknown areas. Text recognition requires Korean OCR.
- **Chaos Navigation.exe** (Route Edition) — Plan routes without achievement tracking or OCR.

Both editions support Sortie Mode, which prioritizes routes through at least one Chaos Anchor per floor when possible.

Use **Achievements Update.exe** to apply a shared `.cnlist` catalog to the Full Edition.

## Upgrading to 1.0.8

Close all three programs and extract the release ZIP into your existing folder. Leave the old data folders in place.

- On first launch, any of the three programs can copy your progress and settings from `통합판 데이터` and `전용판 데이터` into a shared `Data` folder. It then moves the original folders into `backup` next to the executables.
- If `Data` already exists, the programs keep its contents and move any remaining legacy folders to `backup` without merging them.
- New installations use `Data` and do not create `backup` unless a legacy folder is present.

Keep `Data` when updating or moving to another PC.
