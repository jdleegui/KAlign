import json, os, datetime
DEST = r'C:\Users\2647619\OneDrive - Hyundai Motor and Kia\바탕 화면\광명)3차원측정 공정검토\검토 리포트\22111-2S800_홀번호지도'
j = json.load(open(os.path.join(DEST, 'hole_map.json'), encoding='utf-8'))
NAME = {'TOP': '상면 TOP', 'BOTTOM': '하면 BOTTOM', 'FRONT': '전면 FRONT', 'BACK': '후면 BACK(REAR)', 'LEFT': '배기측 LEFT(EXHAUST)', 'RIGHT': '흡기측 RIGHT(INTAKE)'}
L = ['# 22111-2S800 헤드 홀번호 지도 (K-align OK/NG 표시용)\n',
     '작성 ' + datetime.date.today().isoformat() + '. 이 폴더의 파일은 모두 새로 만든 사본이며, 원본 3D(.asm/.prt), 도면(.dwg), 홀 차트(.xlsx)는 바꾸지 않았다.\n',
     '## 파일', '| 파일 | 용도 |\n|---|---|',
     '| `*_numbered.png` | 홀번호를 얹은 면 이미지 (사람이 보는 용도) |',
     '| `*_base.png` | 번호 없는 같은 크기 이미지. K-align 이 이 위에 OK/NG 마커를 그린다 |',
     '| `hole_map.json` | 홀번호별 마커 좌표(픽셀), 위치 신뢰도(`confidence`), 근거(`source`), 관련 OP, 명칭, 사양 |\n',
     '## 위치 신뢰도 (confidence)',
     '위치는 Creo 에서 내보낸 STEP(원통면 축 위치·방향·반지름, 어셈블리 좌표계 하나)과 측정 파일의 기계 좌표(기준값)로 다시 구했다.',
     '| 등급 | 뜻 | 이미지 표시 |\n|---|---|---|',
     '| A | 측정 파일 기계 좌표가 CAD 원통 축선과 mm 단위로 일치(상면 OP40 31개 전부, 하면 OP40 22개 전부, 정/후면 OP60). 밸브 가이드·시트 열은 CAD 에서 같은 Z 패턴이 OP40·OP50 기계 Z 와 일치해 CAD 위치로 확정 | 흰 원 |',
     '| B | 스펙 지름과 같은 CAD 원통 축선 중 현재 위치에서 가장 가까운 것으로 맞춤(이동 15px 이하) | 흰 원 + 가운데 점 |',
     '| C | 기계 좌표도 CAD 원통도 확인하지 못한 홀. 엑셀 차트·도면 지시선 기준의 대략 위치 | 주황 점선 원 |\n',
     '## 면별 현황', '| 면 | 이미지(px) | 표기 홀 | A | B | C |\n|---|---|---|---|---|---|']
for f, v in j['faces'].items():
    c = {'A': 0, 'B': 0, 'C': 0}
    for h in v['holes'].values(): c[h['confidence']] += 1
    L.append('| %s | %dx%d | %d | %d | %d | %d |' % (NAME[f], v['size'][0], v['size'][1], len(v['holes']), c['A'], c['B'], c['C']))
L += ['\n## 한계',
      '- 상면·하면·정면·후면은 기계 좌표와 CAD 가 0.1px 안에서 일치한다. 하면 시트(BT31~46)는 CAD 위치 기준으로 이전 값보다 약 16mm(23px) 옮겼다.',
      '- 측면 두 면(LEFT, RIGHT)은 포트면이 기울어져(28° 등) 축 정렬 변환으로는 맞지 않는다. RIGHT 는 N1~N5 를 CAD 28° 원통과 mm 단위로 확인했으나 이 면 이미지를 비등방 배율로 맞춰야 해 오차 3~4px 이고, 측면 이미지는 정면 투영이 아니라 모든 홀을 B 이상으로 올리지 못했다. LEFT/RIGHT 전부 C 이다.',
      '- N6~N13, N14·N16·N17, N20, BT 일부, T 일부는 측정 파일에 좌표가 없고 CAD 후보가 현재 위치와 15px 넘게 달라(다른 홀일 수 있음) 자동으로 옮기지 않았다. C 로 표시했다.',
      '- 도면에 번호가 없어 표기하지 못한 홀: T77, BT59, E14, E15. (BT43 은 같은 EX 밸브 시트 열의 CAD 위치로 추가했다.)',
      '- 같은 3D 이미지에는 공구용 형상이 겹쳐 보여, 번호 아래 형상이 헤드가 아닐 수 있다.']
open(os.path.join(DEST, 'README.md'), 'w', encoding='utf-8').write('\n'.join(L) + '\n')
print('ok')
