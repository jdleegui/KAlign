# K-align 과 HDIA Build 26 일치 검증 (2026-12-02)

HDIA.exe Build 26(2026-10-02)의 계산 클래스를 화면 없이 실행하는 도구(`HdiaRef`)를 만들어, 같은 입력을 K-align 과 나란히 돌렸다.
상세 결과: 검토 리포트 `HDIA_vs_K-align_비교리포트.html`, 도구: 검토 리포트 `HDIA_비교_도구\`.

## 결과
- 검증 데이터 34사례: 매핑, 각도·공정 보정값, 항목별 보정 후 값, 판정, 자동 체크, 합계 22,282개 값 중 차이 0.
- 현장 측정 파일 85건(HDIA 프로그램 폴더의 `데이터`): 내부값과 저장 NC 모두 85/85 동일.
- 현장 정답 NC 대비: OP40 26/26, OP60 20/20, OP50 16/22(PH1007 Z 부호 6줄). OP50 은 정답을 만든 시점의 설정(PH1153·PH1154 X 반전 True/False)을 적용하면 두 프로그램 모두 22/22.
- 단위 시험 252개 통과(F9 기대값 `TestData\expected.txt` 는 Build 26 엔진 결과로 재생성, 이전본은 `expected_build21.txt.bak`).

## 이번에 HDIA Build 26 에 맞춘 규칙
1. 탭 규격 직경: 표에 없는 `M8*1.25` 형식은 (호칭 - 피치) ± 0.1 허용 (`Util.IsTapDrillMatch`)
2. `[EquivalentOperationList_0xx]` 동등 공구 목록 (앱 Config 에 `[EquivalentOperationList_50] Item1 = T52,T63`)
3. 형상 이름 찾기: 공백 제거 + 대소문자 무시 (`CmmReader.Find`). NormalizedNameMatch 옵션 없이도 같은 결과
4. `[MatchingExclude]` = 측정이 없을 때 경고만 생략(매핑은 막지 않음)
5. 판정: 기준과 절대값이 같으면 부호로 판단, 공차 0/0 항목은 항상 OK
6. 경계(LIMIT): |보정 후 편차| ≥ |상한| × 비율, 설정이 없으면 80%
7. 공정 단계: 각도 보정값이 NaN 이면 0
8. `CUT LOT N0;0.762` 처럼 ';' 가 둘인 이름은 마지막 ';' 뒤를 이름으로 읽음(원본과 같게)
9. 공구 번호는 첫 토큰 전체로 비교(`T18_MILLING` ≠ `T18`), 정규화 제거
10. SKIP_SAVE_* 8개 모두 False (기능은 남김)

## 남은 차이
- 없음(위 입력 범위에서). OP50 340도 블록 부호는 설정 값 차이이며 Config 의 `PH1153`·`PH1154` 첫 번째 반전 칸으로 정한다(현재 앱 Config 는 True = 8/21 운영본, 10/23 11:46 이후 사례는 False).
