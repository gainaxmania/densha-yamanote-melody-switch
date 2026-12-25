# 電車でＧＯ！！ はしろう山手線 (Switch) 발차 멜로디 전환 패치

역 발차 벨을 역별 발차 멜로디로 바꾸고, 게임 안 설정에서 **과거(2004년) / 현재(2026년)** 멜로디를 고를 수 있게 하는 비공식 패치 제작 도구입니다.

*Unofficial tool that builds a departure melody patch for the Switch version, with a past/current switch in the sound settings. It contains no game files and no audio: you need your own game dump and your own melody recordings. Build from a base-game (no update) dump; the resulting patch was confirmed working on a real console with game version 1.1.1.*

> **이 저장소에는 게임 파일과 멜로디 음원이 없습니다.** 저작권 때문에 완성된 패치는 배포하지 않습니다. 본인이 소유한 게임의 덤프와 직접 준비한 음원으로 각자 만들어야 합니다. 음원이 든 결과물을 다른 사람에게 공유하지 마세요.

## 기능

- 메인 메뉴 → `オプション` → `サウンド` 맨 윗줄에서 `過去` / `現在` 선택
- 선택은 세이브에 저장
- 역 발차 멜로디에만 적용. 안내 방송, 음성, 효과음은 그대로
- 한쪽 시대의 음원만 있는 역은 설정과 상관없이 그 곡을 재생. 둘 다 없으면 원래 벨

## 지원 버전

| 게임 버전 | 패치 만들기 (덤프) | 실기에서 사용 |
|---|---|---|
| 업데이트 없음 | 가능 | 가능 |
| **1.1.1** (`v131072`) | 불가 | **작동 확인** |
| 1.1.0, 1.1.1보다 새로운 버전 | 불가 | 확인 안 됨 |

패치는 **업데이트 없는 버전의 덤프**로 만들고, 완성된 파일을 그대로 1.1.1에 넣습니다. 1.1.1용으로 따로 만들 필요는 없습니다. 게임 버전은 HOME 메뉴에서 게임을 고르고 `+` 버튼을 누르면 보입니다.

## 필요한 것

- `電車でＧＯ！！ はしろう山手線` 일본판, Title ID `0100BC501355A000`. 실기 버전은 위의 표를 확인하세요.
- 직접 덤프한 게임의 `romfs` 폴더. 업데이트를 적용하지 않은 본편이어야 하며, 다르면 도구가 멈춥니다. nxdumptool을 쓴다면 RomFS를 뽑을 때 업데이트를 선택하지 않습니다.
- Atmosphère를 쓰는 Switch
- Windows 10/11 (PowerShell 5.1 기본 포함)
- [VGAudio](https://github.com/Thealexbarney/VGAudio/releases)의 `VGAudioCli.exe`
- 멜로디 WAV 파일 (16비트, 44.1kHz 또는 22.05kHz)

## 패치 만들기

1. 이 저장소를 내려받아 압축을 풉니다 (`Code` → `Download ZIP`).
2. `VGAudioCli.exe`를 `build.ps1` 옆에 둡니다.
3. `melodies` 폴더에 WAV 파일을 넣습니다. 파일 이름은 [melodies.csv](melodies.csv)의 번호를 씁니다 (예: `10201.wav`). 앞뒤 무음은 미리 잘라 두세요. 음량은 도구가 맞춥니다.
4. 이 폴더에서 PowerShell을 열고 실행합니다. 경로는 본인의 `romfs` 폴더로 바꿉니다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1 -RomFs "D:\dump\romfs"
```

`Done.`이 나오면 `out\atmosphere` 폴더가 완성된 패치입니다. 없는 음원은 경고로 알려 줍니다. 48곡을 전부 갖추지 않아도 만들 수 있습니다.

## 설치

1. **세이브를 백업합니다** (JKSV 등).
2. 게임을 완전히 종료합니다.
3. `out\atmosphere` 폴더를 SD 카드 루트에 복사하고, 묻는 경우 합치기와 덮어쓰기를 선택합니다.
4. 아래 두 파일이 있는지 확인합니다.

```text
atmosphere/contents/0100BC501355A000/romfs/DgocGame/Content/
├ Paks/pakchunk1-Switch_99_P.pak
└ Sound/std_se.acb
```

pak 이름은 바꾸지 마세요. 이름의 청크 번호가 맞지 않으면 게임이 파일을 읽지 않습니다.

## 게임에서 고르기

1. 메인 메뉴 → `オプション` → `サウンド`
2. 위로 한 번 눌러 맨 윗줄 `発車メロディ ◀ 過去 ▶`로 이동
3. 좌우로 `過去` / `現在` 선택
4. 취소 버튼으로 나가면 저장

처음에는 `過去`입니다. `初期設定に戻す`는 이 항목을 바꾸지 않습니다.

## 제거

1. 게임에서 `過去`로 돌려놓고 저장합니다.
2. SD 카드에서 위의 두 파일을 지웁니다.

## 역별 곡 바꾸기

[station_map.csv](station_map.csv)의 `Past`와 `Current`에 곡 번호를 적습니다. `25`는 원래 벨입니다. 고친 뒤 `build.ps1`을 다시 실행하세요. 기본값은 팬 자료를 참고한 것이라 실제 역과 다를 수 있습니다.

## 문제 해결

| 증상 | 확인할 것 |
|---|---|
| 모든 역이 원래 벨 | 폴더 위치와 pak 이름, Atmosphère로 부팅했는지 |
| 일부 역만 원래 벨 | 빌드할 때 `missing melodies` 경고가 있었는지 |
| 맨 윗줄이 `設定` 그대로 | pak이 읽히지 않음. 위 두 파일을 다시 복사 |
| 과거/현재를 바꿔도 같은 소리 | 야마노테선 역에서 확인. 다른 노선은 대부분 한 곡뿐 |
| `different game version` | 업데이트가 적용된 덤프. 업데이트 없이 다시 덤프 |
| 게임을 업데이트한 뒤 이상 | 지원 버전 표 확인. 두 파일을 지우면 원래 상태 |

## 주의

- TAITO, 각 철도 회사, 음원 권리자와 관계없는 비공식 프로젝트입니다. 게임과 멜로디의 권리는 각 권리자에게 있습니다.
- 세이브의 쓰이지 않는 칸에 선택값을 저장합니다. 사용에 따른 책임은 사용자에게 있습니다.
