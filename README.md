# CZN HUD

[English](#english) · [한국어](#한국어)

## English

Use CZN HUD to track map routes and seasonal achievements and manage your progress for each season.

[User guide](https://kkooyeyeh.github.io/CZN-HUD/) · [Latest release](https://github.com/KkooYeYeh/CZN-HUD/releases/latest)

### Installation

For a new installation on 64-bit Windows, extract `CZN.HUD.zip` to an empty folder and run `CZN HUD.exe`.

#### Updating an existing installation

1. Save your changes and exit CZN HUD completely, including from the system tray.
2. Extract `CZN.HUD.zip` directly into the folder containing your existing `CZN HUD.exe`. Replace files with the same names and leave your data folders in place.
3. Run `CZN HUD.exe`. If **데이터 연동** (Import data) appears at the top of the window, select it to import completed seasonal achievements and choice history.

The import excludes settings and tile data. Check your records before deciding whether to clean up old files.

CZN HUD stores settings in `Settings.json`, shared records in `DB\common.czn`, and progress for each season in a `.czn` file under `DB\Archv`. Manually replacing an official season list can break its link to your records.

### Building from source

You need Windows x64, PowerShell 7, .NET Framework 4.8, and Windows WinMetadata. From the repository root, run `src\Source\Build.cmd HUD`. The build writes its output to `src\Ready` and copies the official season lists from `dist\DB\Archv` automatically. The first time you run your own build, allow CZN HUD to create a local installation record. If the executable differs from the signed release, the app displays only the development build number.

`src/BuildInfo.json` contains the build input identifiers and the executable hash. The signed `update.json` at the repository root lists the release version and official season lists.

---

## 한국어

CZN HUD에서 맵 경로와 시즌 업적을 추적하고 시즌별 진행 기록을 관리할 수 있습니다.

[사용 가이드](https://kkooyeyeh.github.io/CZN-HUD/) · [최신 릴리스](https://github.com/KkooYeYeh/CZN-HUD/releases/latest)

### 설치 방법

Windows 64비트에서 처음 설치할 때는 `CZN.HUD.zip`을 빈 폴더에 풀고 `CZN HUD.exe`를 실행하세요.

#### 기존 폴더에 덮어쓰기

1. 변경 사항을 저장하고 알림 영역에서도 CZN HUD를 완전히 종료하세요.
2. `CZN.HUD.zip`을 기존 `CZN HUD.exe`가 있는 폴더에 바로 풀고, 같은 이름의 파일은 덮어쓰세요. 기존 데이터 폴더는 그대로 두세요.
3. `CZN HUD.exe`를 실행하세요. 상단에 **데이터 연동**이 표시되면 선택해 시즌 업적 완료 기록과 선택지 이력을 가져오세요.

이전 버전의 설정과 타일 정보는 연동되지 않습니다. 이전 파일 정리는 기록을 확인한 뒤 선택하세요.

설정은 `Settings.json`, 공통 기록은 `DB\common.czn`, 시즌별 진행 기록은 `DB\Archv`의 `.czn`에 저장됩니다. 공식 목록을 직접 덮어쓰면 기록과 연결되지 않을 수 있습니다.

### 소스 빌드

소스 빌드에는 Windows x64, PowerShell 7, .NET Framework 4.8과 Windows WinMetadata가 필요합니다. 저장소 루트에서 `src\Source\Build.cmd HUD`를 실행하면 `src\Ready`에 결과가 생성됩니다. 공식 목록은 `dist\DB\Archv`에서 자동으로 복사됩니다. 직접 빌드한 실행 파일은 처음 실행할 때 로컬 설치 정보 생성을 승인하세요. 서명된 공개본과 일치하지 않으면 개발 번호만 표시됩니다.

`src/BuildInfo.json`에서 빌드 입력 식별값과 실행 파일 해시를 확인할 수 있습니다. 배포 버전과 공식 시즌 목록은 루트의 서명된 `update.json`에서 확인합니다.
