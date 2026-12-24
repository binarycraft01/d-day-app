# D-Day Desk

**PC 바탕화면용 디데이 앱**

PC 바탕화면에 중요한 디데이를 표시하는 앱.

## 만든 이유
컴퓨터를 켜면 중요한 일정들 D-day가 나왔으면 좋겠어서 이런거 지원하는 프로그램(유료라도 살 의향이 있었건만...)을 찾았으나 없어서 그냥 만들었음.

## 주요 기능
- 일정을 카드로 표시, 보기 방식 4종 (작은 카드, 중간 카드, 큰 카드, 목록)
- 그룹별로 골라 보기, 그룹마다 일정 개수 표시
- 분류 11개, 키워드 120개(커플, 생일, 시험, 다이어트 등)에서 골라 일정 추가
- 세는 방법 5종: 디데이, 날짜수, 개월수, 만 나이, 생일
- 반복 (매주, 매월, 매년), 음력 날짜 자동 변환
- 카드마다 아이콘, 배경 색, 배경 사진 지정
- 당일, 1일, 3일, 7일, 30일 전 알림 (앱이 켜져 있을 때)
- 다크 / 라이트 / 자동(Windows 앱 테마를 따라감) 모드, 테마 8종 (흰색과 검정의 기본, 색 7종). 어두운 화면에서는 색의 채도와 명도를 낮춤
- 가장자리 드래그로 창 크기 조절 (폭에 맞춰 카드 열 수 변경), 글자와 카드 크기 70~200%
- D-7 이내와 당일 일정 강조
- 현재 날짜와 시각 표시, 자정에 D-Day 자동 갱신
- 투명도 조절, 항상 위 표시, 날짜순 정렬
- 윈도우 시작 시 자동 실행 켜고 끄기
- 최소화, 최대화, 닫기 버튼 (Windows와 같은 Caption buttons)
- 작업 표시줄과 System Tray에 표시, 작업 표시줄은 설정에서 끄기
- × 버튼의 동작 선택 (완전 종료 / 백그라운드 유지)
- 설정의 '앱 정보와 개발 기록'에서 만든 사람, 만든 툴, 만든 이유, 2024년 첫 버전부터의 기록 보기
- 드래그로 위치 이동, 위치 기억 (보조 모니터 포함, 모니터 분리 시 화면 안으로 자동 복귀)

## 설치 및 실행
.NET Framework 4.x가 기본 탑재된 Windows 10/11에서 별도 설치 없이 빌드된다.

1. 저장소를 내려받는다 (Code → Download ZIP)
2. `compile.bat` 실행 → `D-Day_Desk.exe` 생성 (최초 1회)
3. `D-Day_Desk.exe` 실행
   - `events.txt`가 없으면 첫 실행 때 `events.sample.txt`를 복사해 만들어준다

> "Windows의 PC 보호" 경고가 뜨면 **추가 정보 → 실행**. 개인 제작 프로그램이라 코드 서명이 없어서 나오는 경고다.

압축을 풀면 보이는 **`README.txt`** 에 같은 안내가 들어 있다 (메모장으로 바로 열림).

## 사용법
| 조작 | 동작 |
|---|---|
| 왼쪽 위 그룹 버튼 | 그룹 선택, 그룹 관리 |
| 보기 방식 버튼 | 작은 카드 / 중간 카드 / 큰 카드 / 목록 |
| + | 일정 추가 |
| 새로고침, 연필, 톱니바퀴 버튼 | 새로고침, 전체 편집, 설정 |
| 우클릭 | 메뉴 (`events.txt` 직접 열기 등) |
| 카드 클릭 | 수정, 삭제 |
| 마우스 휠 | 목록 스크롤 |
| 드래그 | 위치 이동 |
| 가장자리, 모서리 드래그 | 창 크기 조절 (우클릭 메뉴에서 내용에 맞춤으로 복원) |
| 작업 표시줄 오른쪽 아이콘 | 클릭하면 위젯을 앞으로, 우클릭하면 메뉴 (숨기기, 종료 등) |
| Ctrl + 휠 | 글자와 카드 크기 (70~200%) |

버전별 변경 내용은 [CHANGELOG.md](CHANGELOG.md). 빌드할 때 이 파일이 exe 안에 들어가서 앱에서도 같은 내용을 볼 수 있다.

### events.txt
메모장으로 직접 고쳐도 된다. 한 줄에 하나씩, 날짜 뒤 옵션은 `|`로 구분하며 모두 생략 가능.

```
새해=2027-01-01
프로젝트 마감=2027-01-15|red|group:직장|alarm:0,1
설날=2026-01-01|lunar|repeat:yearly
```

| 옵션 | 값 |
|---|---|
| 색상 | red / orange / yellow / green / blue / indigo / violet |
| `mode:` | days(날짜수) / months(개월수) / age(만 나이) / birthday(생일), 생략하면 디데이 |
| `repeat:` | weekly / monthly / yearly |
| `lunar` | 음력 날짜 (평달 기준, 약 2050년까지) |
| `group:` | 그룹 이름 |
| `icon:` | calendar, heart, cake, star, exam, baby, paw, plane, scale, home, school, health, ring, work, mic, medal, moon, gift, coin, car |
| `img:` | `images` 폴더 안 사진 파일 이름 |
| `alarm:` | 며칠 전에 알릴지, 쉼표로 여러 개 (0 = 당일) |

### settings.txt
설정 창에서 바꾸면 자동 저장된다. 직접 수정도 가능.

| 항목 | 값 |
|---|---|
| `theme` | basic / red / orange / yellow / green / blue / indigo / violet |
| `tinted` | true (v9.0 이후에 저장한 설정이라는 표시) |
| `mode` | dark / light / auto |
| `opacity` | 40 ~ 100 (%) |
| `topmost` | true / false |
| `sort` | true / false (날짜순 정렬) |
| `taskbar` | true / false (작업 표시줄에도 표시) |
| `closetotray` | true / false (× 버튼: 백그라운드 유지 / 완전 종료) |
| `scale` | 70 ~ 200 (%, 글자와 카드 크기) |
| `size` | auto 또는 너비x높이 (창 크기, 배율 100% 기준 픽셀) |
| `view` | small / medium / large / list (보기 방식) |
| `settingssize` | auto 또는 너비x높이 (설정 창 크기) |
| `group`, `groups` | 지금 보는 그룹, 그룹 목록 (구분 기호 `\|`) |

## 업데이트 방법
새 버전 폴더에 기존 폴더의 `events.txt`, `settings.txt`, `position.txt`와 `images` 폴더(v7.0부터)를 옮기고 새 exe를 실행한다.
예전 버전에서 자동 시작을 켜 두었다면 새 폴더가 비어 있을 때 첫 실행에서 일정과 설정을 자동으로 복사해 온다. 자동 시작 등록도 새 이름으로 옮겨지므로, 확인한 뒤 예전 `D-Day_App.exe`나 `DDayWidget.exe`는 지워도 된다.

## 지우는 방법
1. 설정에서 자동 시작을 끈다 (켜 두었다면 레지스트리 `HKCU\...\Run`의 `D-Day_Desk` 항목으로 등록되어 있음)
2. 위젯을 종료하고 폴더를 삭제

## 기술 스택
- C# 5 / Windows Forms (.NET Framework 4.x 내장 `csc.exe`로 빌드)
- 외부 라이브러리 없음

## 히스토리
- **2024.11** Electron(Node.js/HTML) 버전으로 처음 제작. Perplexity의 도움을 받음. 해당 버전은 커밋 `3fbb7da`에 보존.
- **2026** C# WinForms로 전면 재작성. Claude와 함께 개발. 버전별 내용은 [CHANGELOG.md](CHANGELOG.md).

## 라이선스
[MIT License](LICENSE) — 자유롭게 사용, 수정, 재배포 가능. 저작권 표기와 라이선스 문구는 유지.

## 만든 사람
© 2026 김민수, Built with Claude
