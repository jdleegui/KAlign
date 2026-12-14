// 헤드 6면 홀번호 지도: 슬라이드 한 장. 입력: layout.json, slide_*.png, coverage.json
const pptxgen = require("pptxgenjs");
const fs = require("fs");
const path = require("path");

const L = JSON.parse(fs.readFileSync(path.join(__dirname, "layout.json"), "utf8"));
const COV = JSON.parse(fs.readFileSync(path.join(__dirname, "coverage.json"), "utf8"));
const OUT = process.argv[2] || path.join(__dirname, "head_holemap.pptx");

const C = { bg: "0B1E33", text: "F2F5F8", muted: "8FA3B8", accent: "D9822B", frame: "24435F" };
const FONT = "Malgun Gothic";
const NAME = { TOP: "TOP  상면", BOTTOM: "BOTTOM  하면", FRONT: "FRONT  전면", BACK: "BACK  후면 (REAR)", LEFT: "LEFT  배기측 (EXHAUST)", RIGHT: "RIGHT  흡기측 (INTAKE)" };
const RANGE = { TOP: "T1~T110", BOTTOM: "BT1~BT102", FRONT: "F1~F19", BACK: "B1~B13", LEFT: "E2~E21", RIGHT: "N1~N21" };

const pres = new pptxgen();
pres.layout = "LAYOUT_WIDE";
pres.title = "22111-2S800 실린더 헤드 홀번호 지도";
const s = pres.addSlide();
s.background = { color: C.bg };

s.addText("22111-2S800 실린더 헤드  홀번호 지도", {
  x: 0.4, y: 0.25, w: 8.6, h: 0.5, margin: 0, fontFace: FONT, fontSize: 24, bold: true, color: C.text, valign: "middle",
});
const total = Object.values(L).reduce((a, f) => a + f.n, 0);
s.addText("K-align OP40·50·60 가공 항목(홀번호) 확인용   ·   6면 " + total + "개 홀", {
  x: 0.4, y: 0.72, w: 8.6, h: 0.25, margin: 0, fontFace: FONT, fontSize: 11, color: C.muted, valign: "middle",
});

for (const face of ["TOP", "BOTTOM", "FRONT", "BACK", "LEFT", "RIGHT"]) {
  const f = L[face];
  s.addImage({ path: path.join(__dirname, f.img), x: f.x, y: f.y + 0.28, w: f.w, h: f.h, altText: face + " 면 홀번호" });
  s.addShape(pres.shapes.RECTANGLE, { x: f.x, y: f.y + 0.28, w: f.w, h: f.h, fill: { type: "none" }, line: { color: C.frame, width: 0.75 } });
  s.addShape(pres.shapes.RECTANGLE, { x: f.x, y: f.y + 0.07, w: 0.1, h: 0.1, fill: { color: C.accent }, line: { color: C.accent, width: 0 } });
  s.addText([
    { text: NAME[face], options: { bold: true, color: C.text } },
    { text: "   " + RANGE[face] + "  ·  표기 " + f.n + "개", options: { color: C.muted } },
  ], { x: f.x + 0.18, y: f.y, w: f.w - 0.18, h: 0.24, margin: 0, fontFace: FONT, fontSize: 11, valign: "middle" });
}

// 하단 주석: 표기하지 못한 홀을 숨기지 않고 적는다
const miss = [];
for (const [face, c] of Object.entries(COV)) if (c.missing.length) miss.push(face + ": " + c.missing.join(", "));
s.addText("차트에는 있으나 도면 뷰에 번호가 없어 표기하지 못한 홀   " + miss.join("   |   "), {
  x: 0.4, y: 7.08, w: 12.5, h: 0.2, margin: 0, fontFace: FONT, fontSize: 8.5, color: C.muted, valign: "middle",
});
s.addText([
  { text: "위치 표시  ", options: { bold: true, color: C.text } },
  { text: "흰 원 = 좌표 확정   ", options: { color: C.muted } },
  { text: "흰 원+점 = CAD 원통 축선   ", options: { color: C.muted } },
  { text: "주황 점선 원 = 근사", options: { color: "FFB040" } },
], { x: 6.0, y: 0.5, w: 6.9, h: 0.25, margin: 0, fontFace: FONT, fontSize: 10, valign: "middle", align: "right", wrap: false });
s.addText("원본 3D: 22111-2s500_head_cyl.asm (Creo)   ·   번호 기준: 22111-2s500_head_cyl_8.dwg   ·   홀 차트: 250512_화)세타Ⅲ TGDI 헤드 HOLE CHART.xlsx", {
  x: 0.4, y: 7.27, w: 12.5, h: 0.18, margin: 0, fontFace: FONT, fontSize: 8, color: C.muted, valign: "middle",
});

pres.writeFile({ fileName: OUT }).then((f) => console.log("saved", f));
