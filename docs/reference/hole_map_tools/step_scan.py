"""STEP(466MB)에서 원통면(CYLINDRICAL_SURFACE)과 필요한 좌표 엔티티만 스트리밍으로 뽑아 pickle로 저장한다.
엔티티는 ';'로 끝나며 여러 줄에 걸칠 수 있다."""
import re, pickle, sys, time

SRC = r'C:\Users\2647619\creo_work\step_out\kalign_head_asm.stp'
OUT = r'C:\Users\2647619\creo_work\holes\step_ents.pkl'
WANT = ('CYLINDRICAL_SURFACE', 'AXIS2_PLACEMENT_3D', 'CARTESIAN_POINT', 'DIRECTION', 'CONICAL_SURFACE')
head = re.compile(r'^#(\d+)\s*=\s*([A-Z_0-9]+)\s*\((.*)$', re.S)

ents = {k: {} for k in WANT}
prod = []          # (id, text) PRODUCT / PRODUCT_DEFINITION 등 부품 경계
other = {}         # 어셈블리 변환 관련
KEEP_OTHER = ('PRODUCT(', 'NEXT_ASSEMBLY_USAGE_OCCURRENCE', 'ITEM_DEFINED_TRANSFORMATION', 'CONTEXT_DEPENDENT_SHAPE_REPRESENTATION',
              'REPRESENTATION_RELATIONSHIP', 'SHAPE_REPRESENTATION(', 'PRODUCT_DEFINITION_SHAPE', 'MANIFOLD_SOLID_BREP', 'ADVANCED_BREP_SHAPE_REPRESENTATION')
t0 = time.time()
buf = []
n = 0
with open(SRC, 'r', encoding='latin-1', errors='replace') as f:
    for line in f:
        line = line.rstrip('\r\n')
        if not buf and not line.startswith('#'):
            continue
        buf.append(line)
        if line.rstrip().endswith(';'):
            txt = ''.join(buf); buf = []
            m = head.match(txt)
            if not m:
                continue
            n += 1
            i, typ, rest = int(m.group(1)), m.group(2), m.group(3)
            if typ in ents:
                ents[typ][i] = rest.rstrip(';').rstrip(')')
            elif typ in ('PRODUCT', 'NEXT_ASSEMBLY_USAGE_OCCURRENCE', 'ITEM_DEFINED_TRANSFORMATION', 'MANIFOLD_SOLID_BREP',
                         'CONTEXT_DEPENDENT_SHAPE_REPRESENTATION', 'ADVANCED_BREP_SHAPE_REPRESENTATION', 'SHAPE_REPRESENTATION',
                         'REPRESENTATION_RELATIONSHIP_WITH_TRANSFORMATION', 'PRODUCT_DEFINITION_SHAPE', 'PRODUCT_DEFINITION'):
                other.setdefault(typ, {})[i] = rest[:400]
print('entities', n, 'sec', round(time.time() - t0))
for k, v in ents.items():
    print(k, len(v))
for k, v in other.items():
    print(k, len(v))
pickle.dump({'ents': ents, 'other': other}, open(OUT, 'wb'))
