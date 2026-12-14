# HDIA ↔ K-align 비교 도구
- `hdia_ref\` : HDIA Build 26 계산 코드(디컴파일 사본)를 화면 없이 실행하는 프로젝트. 계산 클래스는 수정하지 않고 경로·문구·창 호출만 바꿨다. `MSBuild HdiaRef.csproj /p:Platform=x86`
- `run_all.py` 검증데이터 34사례를 두 프로그램으로 실행 / `compare.py` 현장 정답 NC 대비 / `dumpdiff.py` 두 프로그램 내부값 비교
- `run_field.py`, `compare_field.py` : HDIA 데이터 폴더의 현장 측정 파일 85건 비교
- `report_data.py`, `build_report.py`, `report_template.html` : HTML 리포트 생성
- K-align 쪽 덤프 명령: `K-align.Tests.exe --hdiacmp <사례> <Config> <HoleChart> <작업폴더> <출력폴더> <공정> <호기> [개별체크목록]`
- 경로는 이 PC 기준(`C:\Users\2647619\...`)이다. 다른 PC에서는 각 스크립트 맨 위 경로를 바꾼다.
