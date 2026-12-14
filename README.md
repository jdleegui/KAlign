# K-align

3차원 측정(CMM) 결과를 NC 보정 프로그램(O7513 좌표계 / O7013 개별 형상)에 반영하는 보정 프로그램.
현장의 HDIA(Build 26)를 대체하며, 같은 입력에서 같은 결과가 나오도록 검증했다.
대상은 화성 세타3 GDI 헤드 라인 OP40(Fanuc), OP50·OP60(Siemens).

.NET Framework 4.6.1, x86, WinForms, C# 7.3. 외부 패키지 없음.

## 시작하기
1. Visual Studio 2022 로 `K-align.sln` 을 연다(플랫폼 x86). 시작 프로젝트는 `K-align.App`.
2. 빌드와 시험
   ```
   MSBuild K-align.sln -p:Configuration=Release -p:Platform=x86 -restore
   K-align.Tests\bin\x86\Release\K-align.Tests.exe        종료 코드 0 = 통과 (현재 396개)
   ```
3. **개발자는 [docs\개발자_가이드.md](docs/개발자_가이드.md) 부터 읽는다.** 문서 전체 목록은 [docs\README.md](docs/README.md).

## 구성
| 폴더 | 내용 |
|---|---|
| `K-align.Core` | 계산 엔진(UI 없음): 측정 파서, Config, 매핑, 각도·공정·개별 계산, NC 기록, 서버·장비 전송 |
| `K-align.App` | WinForms 앱, 출력 `K-align.exe`. 기본 설정 `Config.ini`, 형상 지도 데이터 `HoleMap\` |
| `K-align.Tests` | 시험 실행기(외부 프레임워크 없음). 단위 시험, 샘플 대조, 검증용 진단 명령 |
| `TestData` | 시험 입력 사본과 기대값, 비밀정보 없는 `Config.test.ini`, `검증데이터\`(현장 보정 전후 NC 210개, 회귀 시험이 사용) |
| `K-align.App\Simulation` | NC 시뮬레이션 검증 화면(단일 HTML, three.js 포함)과 JS 시험 |
| `docs` | 개발자 가이드, 운영(서버·설비 연결), 검증 기록, 설계, 참조 도구 |

## 이름 규칙
폴더·프로젝트·파일·실행 파일은 `K-align`, C# 네임스페이스는 `KAlign`(하이픈 불가).

## 주의
- 상위 서버 전송과 설비 전송(FOCAS)은 **실제 서버·설비에 연결해 본 적이 없다**(가짜 객체로만 시험). 기본값은 꺼짐이며, 첫 연결 때 `docs\운영\` 문서의 확인 항목을 따른다.
- `Config.ini` 에는 현재 계정·암호가 없다. 계정이 필요해지면 저장소에 넣지 말고 `.gitignore` 에 제외 규칙을 추가한다.
- 앱이 실행 중이면 DLL 잠금으로 빌드가 실패한다. 앱을 닫고 다시 빌드한다.
- 시험용 NC 는 `TestData\F9\`(HTH20-40 F9홀 추가 프로그램의 O7513/O7013 실제 파일)이다.
