/* K-align 시뮬레이션: Three.js 3D 뷰어.
 * 화면에는 항상 "공구 1개" 만 그린다: 그 공구의 3D 모양, 보정 전(파랑) 경로, 보정 후(빨강) 경로, 차이 화살표.
 * 공구는 방향을 화면 오른쪽(팁 → 홀더 = +x)에 고정하고, 헤드(공작물)가 NC 각도에 맞게 회전한다.
 *   - 헤드 메시·경로·홀·화살표는 모두 "헤드 좌표"(OP40 부품 좌표 X,Y,Z 를 three 의 (x, y, -z) 로 둔 것) 로 한 묶음(rig)에 담는다.
 *   - rig 는 헤드 중심을 기준으로 현재 NC 각도의 회전(res.dispRot)만큼 돈다. 각도가 바뀌면 부드럽게 돌아간다.
 *   - OP40 은 B축 로터리 테이블, OP50·OP60 은 A축 틸팅 테이블의 각도다.
 * 공작물은 Creo 의 가공 후 헤드(FINISH)를 반투명 메시로 쓰고, 없으면 경로 범위만 쓴다. */
(function (root) {
  'use strict';
  var KSim = root.KSim = root.KSim || {};
  var T = root.THREE;

  function Viewer(canvas, opts) {
    this.canvas = canvas; this.opts = opts || {};
    this.amp = 50; this.showB = true; this.showA = true; this.showArrows = true; this.showHoles = true; this.showRapid = true;
    this.showHead = true; this.showTool = true; this.headOpacity = 0.22;
    this.res = null; this.unit = null; this.holes = {};
    var r = this.renderer = new T.WebGLRenderer({ canvas: canvas, antialias: true, preserveDrawingBuffer: true });
    r.setPixelRatio(Math.min(2, root.devicePixelRatio || 1));
    this.scene = new T.Scene();
    this.camera = new T.PerspectiveCamera(40, 1, 1, 8000);
    this.camera.position.set(500, 420, 500);
    this.controls = new T.OrbitControls(this.camera, canvas);
    this.c = new T.Vector3(-30, 215, -120); this.R = 300;               // 헤드 중심(three)과 반경
    this.controls.target.copy(this.c); this.controls.update();
    this.rig = new T.Group(); this.scene.add(this.rig);                // 헤드 좌표 묶음: 헤드 메시·경로·홀·화살표(NC 각도만큼 회전)
    this.group = new T.Group(); this.rig.add(this.group);              // 선택 공구의 경로·마커
    this.qCur = new T.Quaternion(); this.qTgt = new T.Quaternion(); this.angle = undefined; this.rotating = false;
    this.toolQ = new T.Quaternion().setFromUnitVectors(new T.Vector3(0, 1, 0), new T.Vector3(1, 0, 0));   // 공구 축(팁 → 홀더) = 화면 오른쪽
    this.tip = { B: new T.Vector3(), A: new T.Vector3(), unreached: false };
    this.toolGroup = new T.Group(); this.scene.add(this.toolGroup);   // 3D 공구(보정 전·후)
    this.scene.add(new T.AmbientLight(0xffffff, 0.75));
    var dl = new T.DirectionalLight(0xffffff, 0.7); dl.position.set(300, 800, 400); this.scene.add(dl);
    var dl2 = new T.DirectionalLight(0xffffff, 0.3); dl2.position.set(-300, -200, -300); this.scene.add(dl2);
    var self = this;
    this._last = 0;
    this._anim = function (ts) { requestAnimationFrame(self._anim); self._step(ts || 0); self.controls.update(); self.renderer.render(self.scene, self.camera); };
    this.setTheme(opts && opts.dark);
    this.resize(); this._anim();
  }
  function P(X, Y, Z) { return new T.Vector3(X, Y, -Z); }

  Viewer.prototype.setTheme = function (dark) {
    this.dark = !!dark;
    this.scene.background = new T.Color(dark ? 0x10151b : 0xf3f5f7);
    this.gridColor = dark ? 0x2b3642 : 0xcfd6dd;
    this._rebuildStatic();
    if (this.headMesh) this.headMesh.material.color.set(dark ? 0x7d8ea3 : 0x8c9db0);
  };
  Viewer.prototype.resize = function () {
    var w = this.canvas.clientWidth || 800, h = this.canvas.clientHeight || 600;
    this.renderer.setSize(w, h, false); this.camera.aspect = w / h; this.camera.updateProjectionMatrix();
    (this._lm || []).forEach(function (m) { m.resolution.set(w, h); });
  };
  Viewer.prototype._rebuildStatic = function () {
    if (this.stat) { this.scene.remove(this.stat); this.stat.traverse(function (o) { if (o.geometry) o.geometry.dispose(); }); }
    var g = this.stat = new T.Group();
    var b = this.bounds || { x: [-100, 30], y: [40, 390], z: [-350, 110] };
    var gh = new T.GridHelper(Math.max(900, (b.y[1] - b.y[0]) * 2), 36, this.gridColor, this.gridColor);
    var rr = this.R || 300; gh.position.set(this.c.x, this.c.y - rr - 60, this.c.z); g.add(gh);
    this.scene.add(g);
  };

  /* ---------- 공작물(Creo 헤드 메시) ---------- */
  Viewer.prototype.setHeadMesh = function (d) {
    if (this.headMesh) { this.scene.remove(this.headMesh); this.headMesh.geometry.dispose(); this.headMesh = null; }
    if (!d || !d.v) return;
    function b64(s) { var bin = atob(s), n = bin.length, u = new Uint8Array(n); for (var i = 0; i < n; i++) u[i] = bin.charCodeAt(i); return u.buffer; }
    var V = new Float32Array(b64(d.v)), I = new Uint32Array(b64(d.i));
    var pos = new Float32Array(V.length);
    for (var k = 0; k < V.length; k += 3) { pos[k] = V[k]; pos[k + 1] = V[k + 1]; pos[k + 2] = -V[k + 2]; }   // 부품 → three
    var idx = new Uint32Array(I.length);
    for (var q = 0; q < I.length; q += 3) { idx[q] = I[q]; idx[q + 1] = I[q + 2]; idx[q + 2] = I[q + 1]; }       // z 반전이므로 방향 뒤집기
    var geo = new T.BufferGeometry();
    geo.setAttribute('position', new T.BufferAttribute(pos, 3)); geo.setIndex(new T.BufferAttribute(idx, 1)); geo.computeVertexNormals(); geo.computeBoundingBox();
    var mat = new T.MeshStandardMaterial({ color: this.dark ? 0x7d8ea3 : 0x8c9db0, transparent: true, opacity: this.headOpacity, side: T.DoubleSide, depthWrite: false, roughness: 0.85, metalness: 0.05 });
    this.headMesh = new T.Mesh(geo, mat); this.headMesh.renderOrder = -1; this.rig.add(this.headMesh);
    var bb = geo.boundingBox; this.bounds = { x: [bb.min.x, bb.max.x], y: [bb.min.y, bb.max.y], z: [-bb.max.z, -bb.min.z] };
    this.c.set((bb.min.x + bb.max.x) / 2, (bb.min.y + bb.max.y) / 2, (bb.min.z + bb.max.z) / 2);     // 헤드 중심(three)
    this.R = Math.max(bb.max.x - bb.min.x, bb.max.y - bb.min.y, bb.max.z - bb.min.z) / 2;
    this._rebuildStatic(); this._setAngle(this.angle, true);
  };
  /* ---------- 각도 → 회전 ----------
   * 화면 회전 res.dispRot(각도) 는 행이 화면 x·y·z 축의 헤드(three) 방향이다. rig 의 회전 q 는 헤드 → 화면: v' = Rd·v 이므로 행렬 Rd 를 쿼터니언으로 바꾼다.
   * rig 를 헤드 중심 c 둘레로 돌리기 위해 position = c - q·c 로 둔다(중심이 제자리에 있다). */
  Viewer.prototype._qOf = function (angle) {
    var Rd = this.res && this.res.dispRot ? this.res.dispRot(angle === undefined ? 0 : angle) : [[1, 0, 0], [0, 1, 0], [0, 0, 1]];
    return new T.Quaternion().setFromRotationMatrix(new T.Matrix4().set(Rd[0][0], Rd[0][1], Rd[0][2], 0, Rd[1][0], Rd[1][1], Rd[1][2], 0, Rd[2][0], Rd[2][1], Rd[2][2], 0, 0, 0, 0, 1));
  };
  Viewer.prototype._poseRig = function () { this.rig.quaternion.copy(this.qCur); this.rig.position.copy(this.c).sub(this.c.clone().applyQuaternion(this.qCur)); this.rig.updateMatrixWorld(true); this._placeTools(); };
  Viewer.prototype._setAngle = function (angle, jump) {
    var changed = angle !== this.angle; this.angle = angle; if (!this.res || !this.res.dispRot) { this._poseRig(); return; }
    this.qTgt = this._qOf(angle);
    var fr = this.res.headFrame ? this.res.headFrame(angle === undefined ? 0 : angle) : { ok: true };
    this.headPoseOk = !!fr.ok;      // 맞춘 변환이 없는 각도(공구 교환 위치 등)는 가장 가까운 각도의 자세로 대신하되 헤드는 숨긴다
    if (this.headMesh) this.headMesh.visible = this.showHead && this.headPoseOk;
    if (jump || !changed || this.noAnim) { this.qCur.copy(this.qTgt); this.rotating = false; this._poseRig(); }
    else this.rotating = true;
  };
  /* 매 프레임: 목표 회전으로 부드럽게 돈다(회전 중에도 공구 팁이 경로 위에 머물도록 공구 위치를 다시 놓는다) */
  Viewer.prototype._step = function (ts) {
    if (!this.rotating) return;
    var dt = this._last ? Math.min(0.05, (ts - this._last) / 1000) : 0.016; this._last = ts;
    var ang = this.qCur.angleTo(this.qTgt);
    if (ang < 0.002) { this.qCur.copy(this.qTgt); this.rotating = false; this._last = 0; }
    else this.qCur.rotateTowards(this.qTgt, Math.max(ang * Math.min(1, dt * 7), 0.01));
    this._poseRig();
  };
  Viewer.prototype.setHeadOpacity = function (v) { this.headOpacity = v; if (this.headMesh) this.headMesh.material.opacity = v; };

  /* ---------- 공구 3D(회전체) ----------
   * profile: [[z, r], ...] 팁 z=0 에서 홀더 쪽으로. 중심선은 프로그램 좌표의 Z 축(공구가 아래로 향하는 방향의 반대)이다.
   * 반환: 팁이 원점, 중심선이 +Y(three) 인 메시. 위치·방향은 _placeTool 에서 정한다. */
  function toolGeometry(profile) {
    var pts = profile.map(function (p) { return new T.Vector2(Math.max(0.01, p[1]), p[0]); });
    var g = new T.LatheGeometry(pts, 40);                 // 회전축 = three y
    g.computeVertexNormals(); return g;
  }
  Viewer.prototype._makeTool = function (info, color, opacity) {
    var g = new T.Group();
    if (info && info.profile) {
      var m = new T.Mesh(toolGeometry(info.profile), new T.MeshStandardMaterial({ color: color, transparent: opacity < 1, opacity: opacity, roughness: 0.4, metalness: 0.5, side: T.DoubleSide }));
      g.add(m);
    } else {  // 3D 가 없는 공구: 가는 막대(NC 의 공구 길이만큼)
      var L = (info && Number(info.nc_tl_mm)) || 120;
      var cyl = new T.Mesh(new T.CylinderGeometry(4, 4, L, 16), new T.MeshStandardMaterial({ color: color, transparent: opacity < 1, opacity: opacity }));
      cyl.position.y = L / 2; g.add(cyl);
    }
    return g;
  };

  /* 선택한 공구 단위(unit)를 그린다: 경로 + 3D 공구(보정 전·후) */
  Viewer.prototype.showUnit = function (res, unit) {
    this.res = res; this.unit = unit;
    while (this.group.children.length) { var o = this.group.children.pop(); o.traverse(function (c) { if (c.geometry) c.geometry.dispose(); }); }
    while (this.toolGroup.children.length) this.toolGroup.remove(this.toolGroup.children[0]);
    this._lm = []; this.unitFrames = [];
    if (!unit) { this.cursor = null; return; }
    var fr = res.frames, steps = res.steps, self = this;
    // 선택 단위의 프레임만 모은다(단계 순서대로)
    var list = unit.frames.slice(); this.unitFrames = list;
    var segsB = { cut: [], rapid: [] }, segsA = { cut: [], rapid: [] }, arrows = [];
    var prevStep = -1, prevB = null, prevA = null;
    var HP = function (ang, p) { return res.toHead ? res.toHead(ang, p) : p; };
    this._hp = {};   // 프레임 → {b:[헤드 좌표], a:[...]}
    list.forEach(function (k) {
      var f = fr[k], st = steps[f.step], ang = f.bang, pb = f.pb, pa = [pb[0] + f.dv[0], pb[1] + f.dv[1], pb[2] + f.dv[2]];
      var fromB, fromA;
      if (prevStep === f.step) { fromB = prevB; fromA = prevA; }
      else {
        var q = st.b.from, t = res.partFn ? res.partFn(q[3], q[0], q[1], q[2]) : KSim.toPart(q[3], q[0], q[1], q[2]);
        var fb = [t.X, t.Y, t.Z], fa = fb;
        if (st.a) { var o0 = res.partFn(q[3], 0, 0, 0), d = res.partFn(q[3], st.dOff[0], st.dOff[1], st.dOff[2]); fa = [t.X + d.X - o0.X, t.Y + d.Y - o0.Y, t.Z + d.Z - o0.Z]; }
        fromB = HP(q[3], fb); fromA = HP(q[3], fa);
      }
      var hb = HP(ang, pb), ha = HP(ang, pa);
      var tB = f.cut ? segsB.cut : segsB.rapid, tA = f.cut ? segsA.cut : segsA.rapid;
      tB.push(fromB[0], fromB[1], -fromB[2], hb[0], hb[1], -hb[2]);
      if (!f.unreached) tA.push(fromA[0], fromA[1], -fromA[2], ha[0], ha[1], -ha[2]);
      self._hp[k] = { b: hb, a: ha, fb: fromB, fa: fromA };
      prevB = hb; prevA = ha; prevStep = f.step;
    });
    var size = new T.Vector2(this.canvas.clientWidth || 800, this.canvas.clientHeight || 600);
    function lines(arr, color, width, opacity, dashed) {
      if (!arr.length) return null;
      var geo = new T.LineSegmentsGeometry(); geo.setPositions(arr);
      var mat = new T.LineMaterial({ color: color, linewidth: width, transparent: opacity < 1, opacity: opacity, dashed: !!dashed, dashSize: 6, gapSize: 4, resolution: size });
      self._lm.push(mat); var m = new T.LineSegments2(geo, mat); if (dashed) m.computeLineDistances(); return m;
    }
    this.objs = { bCut: lines(segsB.cut, 0x2f7df6, 2.4, 0.6), bRapid: lines(segsB.rapid, 0x2f7df6, 1.2, 0.3, true), aCut: lines(segsA.cut, 0xe5322d, 2.4, 1), aRapid: lines(segsA.rapid, 0xe5322d, 1.2, 0.75, true) };
    for (var kk in this.objs) if (this.objs[kk]) this.group.add(this.objs[kk]);
    this._buildArrows(); this._buildHoles();
    // 3D 공구 두 벌: 보정 전(파랑 반투명) / 보정 후(빨강)
    this.toolB = this._makeTool(unit.info, 0x2f7df6, 0.45); this.toolA = this._makeTool(unit.info, 0xe5322d, 0.85);
    this.toolGroup.add(this.toolB, this.toolA);
    this.cursor = { frame: -1 };
    var f0 = list.length ? fr[list[0]] : null;
    this._setAngle(f0 ? f0.bang : undefined, true);        // 공구를 바꾸면 처음 각도로 바로 놓고, 재생 중 각도가 바뀔 때만 돌린다
    if (list.length) this.setCursor(0, false);
    this.fitUnit(); this.applyVis();
  };

  Viewer.prototype._buildArrows = function () {
    if (this.arrowGeo) { this.group.remove(this.arrowGeo); this.arrowGeo.geometry.dispose(); this.arrowGeo = null; }
    if (!this.unit) return;
    var fr = this.res.frames, pos = [], amp = this.amp, seenStep = {};
    var self = this, res = this.res;
    this.unitFrames.forEach(function (k) {
      var f = fr[k], mag = Math.abs(f.dm[0]) + Math.abs(f.dm[1]) + Math.abs(f.dm[2]); if (mag < 0.0005) return;
      if (!f.cut) { if (seenStep[f.step]) return; seenStep[f.step] = 1; }
      var a = self._hp[k].b, dv = res.toHeadVec(f.bang, f.dv), b = [a[0] + dv[0] * amp, a[1] + dv[1] * amp, a[2] + dv[2] * amp];
      pos.push(a[0], a[1], -a[2], b[0], b[1], -b[2]);
    });
    if (!pos.length) return;
    var geo = new T.LineSegmentsGeometry(); geo.setPositions(pos);
    var mat = new T.LineMaterial({ color: 0xffb000, linewidth: 1.8, resolution: new T.Vector2(this.canvas.clientWidth || 800, this.canvas.clientHeight || 600) });
    this._lm.push(mat); this.arrowGeo = new T.LineSegments2(geo, mat); this.group.add(this.arrowGeo); this.arrowGeo.visible = this.showArrows;
  };
  Viewer.prototype._buildHoles = function () {
    if (this.holeGroup) { this.group.remove(this.holeGroup); }
    this.holeGroup = new T.Group(); this.group.add(this.holeGroup);
    var res = this.res, seen = {}, self = this;
    this.unit.steps.forEach(function (si) {
      var st = res.steps[si]; if (!st.tag || seen[st.tag] || st.frame0 < 0) return; seen[st.tag] = 1;
      var f = res.frames[st.frame0], m = new T.Mesh(new T.SphereGeometry(2.4, 10, 8), new T.MeshBasicMaterial({ color: self.dark ? 0xffe08a : 0x1f2a36 }));
      var hh = self._hp[st.frame0]; var hp = hh ? hh.b : (res.toHead ? res.toHead(f.bang, f.pb) : f.pb);
      m.position.copy(P(hp[0], hp[1], hp[2])); m.userData = { tag: st.tag, step: st.i }; self.holeGroup.add(m);
    });
  };
  Viewer.prototype.setAmp = function (a) { this.amp = a; if (this.unit) this._buildArrows(); };

  Viewer.prototype.applyVis = function () {
    var o = this.objs || {};
    if (o.bCut) o.bCut.visible = this.showB; if (o.bRapid) o.bRapid.visible = this.showB && this.showRapid;
    if (o.aCut) o.aCut.visible = this.showA; if (o.aRapid) o.aRapid.visible = this.showA && this.showRapid;
    if (this.arrowGeo) this.arrowGeo.visible = this.showArrows;
    if (this.holeGroup) this.holeGroup.visible = this.showHoles;
    if (this.headMesh) this.headMesh.visible = this.showHead && this.headPoseOk !== false;
    if (this.toolB) this.toolB.visible = this.showTool && this.showB;
    if (this.toolA) this.toolA.visible = this.showTool && this.showA;
  };

  /* 선택한 공구의 경로 범위로 카메라를 맞춘다 */
  Viewer.prototype.fitUnit = function () {
    var c = this.c.clone(), r = this.R * 2.3 + 120;
    this._focus = { c: c, r: r };
    this.controls.target.copy(c); this.camera.position.set(c.x + r * 0.35, c.y + r * 0.45, c.z + r * 0.95); this.camera.lookAt(c); this.controls.update();
  };
  Viewer.prototype.fit = function () { if (this.unit) this.fitUnit(); else this.fitAll(); };
  Viewer.prototype.fitAll = function () {
    var c = this.c.clone(), r = this.R * 2.3 + 120;
    this.controls.target.copy(c); this.camera.position.set(c.x + r * 0.35, c.y + r * 0.45, c.z + r * 0.95); this.camera.lookAt(c); this.controls.update();
  };
  Viewer.prototype.view = function (name) {
    var f = this._focus || { c: this.controls.target.clone(), r: 500 }, c = f.c, r = f.r;
    var v = { iso: [0.35, 0.45, 0.95], top: [0.001, 1.6, 0.001], front: [0, 0.05, 1.5], side: [1.5, 0.05, 0] }[name] || [0.35, 0.45, 0.95];
    this.controls.target.copy(c); this.camera.position.set(c.x + r * v[0], c.y + r * v[1], c.z + r * v[2]); this.camera.lookAt(c); this.controls.update();
  };

  /* ---------- 커서: 재생 위치에 3D 공구를 놓는다 ----------
   * 공구 팁이 프로그램 좌표의 현재 점에 오고, 중심선은 부품 좌표에서 면 가공 방향(공구 축)을 따른다.
   * 축 방향은 res.toolAxis(angleDeg) 가 정한다(없으면 +Y). */
  /* 공구는 화면에서 방향이 고정(팁 → 홀더 = 오른쪽)이다. 팁 위치는 헤드 좌표의 현재 점을 rig 회전으로 옮긴 곳이다. */
  Viewer.prototype._placeTools = function () {
    if (!this.unit) return;
    var tb = this.tip.B.clone().applyMatrix4(this.rig.matrixWorld), ta = this.tip.A.clone().applyMatrix4(this.rig.matrixWorld);
    if (this.toolB) { this.toolB.position.copy(tb); this.toolB.quaternion.copy(this.toolQ); }
    if (this.toolA) { this.toolA.position.copy(this.tip.unreached ? tb : ta); this.toolA.quaternion.copy(this.toolQ); this.toolA.visible = this.showTool && this.showA && !this.tip.unreached; }
    if (this._follow) { this.controls.target.lerp(tb, 0.5); }
  };
  /* frac(0~1): 이 점으로 가는 이동의 진행도. 주면 이전 점(h.fb)과 이 점 사이를 보간해서 공구가 부드럽게 움직인다. */
  Viewer.prototype.setCursor = function (unitFrameIdx, focus, frac) {
    if (!this.unit) return;
    var k = this.unitFrames[unitFrameIdx], f = k === undefined ? null : this.res.frames[k]; if (!f) return;
    var h = this._hp[k], hb = h.b, ha = h.a;
    if (frac !== undefined && frac < 1) { var w = Math.max(0, frac); hb = [h.fb[0] + (h.b[0] - h.fb[0]) * w, h.fb[1] + (h.b[1] - h.fb[1]) * w, h.fb[2] + (h.b[2] - h.fb[2]) * w]; ha = [h.fa[0] + (h.a[0] - h.fa[0]) * w, h.fa[1] + (h.a[1] - h.fa[1]) * w, h.fa[2] + (h.a[2] - h.fa[2]) * w]; }
    this.tip.B.set(hb[0], hb[1], -hb[2]); this.tip.A.set(ha[0], ha[1], -ha[2]); this.tip.unreached = !!f.unreached;
    this._follow = false; this._setAngle(f.bang, false); this._poseRig();
    if (focus) { this.controls.target.lerp(this.tip.B.clone().applyMatrix4(this.rig.matrixWorld), 0.5); this.controls.update(); }
    this.cursor.frame = unitFrameIdx;
  };
  /* 공구 교환 구간처럼 NC 이동이 아닌 위치: 프로그램 좌표(X,Y,Z)와 각도로 팁을 놓는다(보정 전·후 같은 위치) */
  Viewer.prototype.setTipProg = function (ang, p) {
    if (!this.unit || !this.res || !this.res.partFn) return;
    var q = this.res.partFn(ang, p[0], p[1], p[2]), h = this.res.toHead(ang, [q.X, q.Y, q.Z]);
    this.tip.B.set(h[0], h[1], -h[2]); this.tip.A.copy(this.tip.B); this.tip.unreached = false;
    this._follow = false; this._setAngle(ang, false); this._poseRig();
  };
  Viewer.prototype.highlightSteps = function (stepIdxs) {
    if (this.hl) { this.group.remove(this.hl); this.hl.geometry.dispose(); this.hl = null; }
    if (!this.unit || !stepIdxs || !stepIdxs.length) return;
    var res = this.res, pts = [];
    stepIdxs.forEach(function (si) { var st = res.steps[si]; if (!st || st.frame0 < 0) return; for (var q = 0; q < st.frames; q++) { var f = res.frames[st.frame0 + q], h = res.toHead ? res.toHead(f.bang, f.pb) : f.pb; pts.push(P(h[0], h[1], h[2])); } });
    if (pts.length < 2) return;
    this.hl = new T.Line(new T.BufferGeometry().setFromPoints(pts), new T.LineBasicMaterial({ color: 0xffd400 })); this.group.add(this.hl);
  };
  Viewer.prototype.pick = function (clientX, clientY) {
    if (!this.holeGroup) return null;
    var rc = this.canvas.getBoundingClientRect(), v = new T.Vector2(((clientX - rc.left) / rc.width) * 2 - 1, -((clientY - rc.top) / rc.height) * 2 + 1);
    var ray = new T.Raycaster(); ray.setFromCamera(v, this.camera);
    var hit = ray.intersectObjects(this.holeGroup.children, false)[0];
    return hit ? hit.object.userData : null;
  };

  /* 모델(STL) 추가: 부품 좌표(mm) 로 저장된 파일 */
  Viewer.prototype.addStl = function (name, buf) {
    var geo = new T.STLLoader().parse(buf); geo.computeVertexNormals();
    var mat = new T.MeshStandardMaterial({ color: this.dark ? 0x56677a : 0x9fb0c0, transparent: true, opacity: 0.28, side: T.DoubleSide, depthWrite: false });
    var mesh = new T.Mesh(geo, mat); mesh.scale.set(1, 1, -1); mesh.name = name;
    this.models = this.models || {};
    if (this.models[name]) { this.scene.remove(this.models[name]); this.models[name].geometry.dispose(); }
    this.models[name] = mesh; this.scene.add(mesh); return mesh;
  };
  Viewer.prototype.snapshot = function () { this.renderer.render(this.scene, this.camera); return this.canvas.toDataURL('image/png'); };

  KSim.Viewer = Viewer;
})(typeof window !== 'undefined' ? window : globalThis);
