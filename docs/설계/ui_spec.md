# HDIA UI 계층 재구현 명세서

- 대상: WinForms 앱 HDIA (.NET Framework 4.6.1), 디컴파일 C# 소스 정적 분석 결과
- 범위: 화면(UI) 계층 33개 클래스. clsNCData / clsCMMData / clsCommon / NCUpdater / IniControl / clsLicense는 호출 지점의 메서드명만 기록하고 내부는 다루지 않는다. WorkView_Send.uploadResult도 요약만 기록한다.
- 표기 규칙
  - 위치/크기는 (x,y) w×h, 단위 px, 디자이너 값이다. 생성자나 Resize 코드가 덮어쓰는 값은 따로 적는다.
  - 모든 폼과 컨트롤은 `AutoScaleMode=Font`, `AutoScaleDimensions=(7,12)`다. 이 표기는 일일이 반복하지 않는다.
  - `추정`은 소스에서 직접 확인하지 못한 판단이다. 그 외 서술은 소스에서 확인했다.
  - TabIndex 등 의미 없는 속성은 생략했다.
  - 설정 파일의 ID, 비밀번호, 서버 주소 값은 기록하지 않았다. 키 이름만 적는다.

---

## 1. 화면 전체 구조

### 1.1 FrmMain 기본 속성

| 항목 | 값 |
|---|---|
| 창 제목 | `HDIA - 3D 보정 NC 시스템`. `FrmMain_Load`에서 `Application.StartupPath\Version.ini`가 있으면 `" - V{Major}.{Minor}.{Release}.{Build}"`를 덧붙인다. 읽는 곳은 `[Version]` 섹션이고, `IniControl.ReadInteger(path,"Version",key,0)`를 쓴다. |
| 클라이언트 크기 | 1318×804 |
| 최소 크기 | 지정 없음. `MinimumSize`를 대입하는 코드가 없다. FormBorderStyle, MaximizeBox, MinimizeBox도 기본값(크기 조절 가능)이다. |
| 시작 위치 | CenterScreen |
| 배경 | 디자이너는 `SystemColors.Control`이고, 생성자와 `initControls`에서 `ThemeColors.crBackgroundMainForm`(38,38,38)으로 덮어쓴다. 같은 대입이 두 번 있다. |
| 아이콘 | resx의 `$this.Icon`. 디컴파일 결과에는 내용이 없다. |
| 상단 메뉴 바 | `MenuStrip`은 없다. 상단 바는 `MenuRadioButton` 4개와 `btnOpenAxisFrm` 1개다. |
| 진입점 | `Program.Main`: `EnableVisualStyles`, `SetCompatibleTextRenderingDefault(false)`, `clsCommon.GetLogDataPath()` 폴더가 없으면 생성, `Application.Run(new FrmMain())` |

### 1.2 컨트롤 트리

Dock과 Anchor는 괄호로 표기한다.

```
FrmMain (Form 1318x804)
├ radioBtnMenuMain    (12,12)  102x36 "메인"
├ radioBtnMenuReport  (120,12) 102x36 "비교 리포트"
├ radioBtnMenuNC      (228,12) 102x36 "NC 비교"
├ radioBtnMenuSend    (336,12) 102x36 "장비전송"
├ btnOpenAxisFrm      (1140,8) 170x42 "좌표계 설정" [Anchor Top|Right]
└ splitContainerMain  (ColorSplitContainer) [Dock Bottom] Orientation=Horizontal
    │ 디자이너 (0,166) 1318x638, SplitterDistance 471, SplitterWidth 2(코드), FixedPanel=Panel2(코드)
    ├ Panel1
    │  └ splitContainerWork (ColorSplitContainer) [Dock Fill]  Orientation=Vertical(기본)
    │      │ SplitterDistance 298(디자이너) → 코드에서 Panel1.Width+80 (이 계산식으로는 378, 추정), SplitterWidth 2, FixedPanel=Panel1
    │      ├ Panel1 : workMenuMain / workMenuReport / workMenuNC / workMenuSend   (각각 Dock Fill, 한 번에 하나만 Visible)
    │      └ Panel2 : workViewMainCMMData / workViewMainNCData / workViewMainResult /
    │                 workViewReport / workViewNC / workViewSend       (각각 Dock Fill, 한 번에 하나만 Visible)
    │                 workViewTitle                                    (Dock Top)
    └ Panel2
       └ textBoxOutput (TextBox) [Dock Fill] Multiline, BorderStyle None, ScrollBars Vertical,
                       BackColor (38,38,38), ForeColor (235,235,235), ContextMenuStrip=cms
```

- **Panel2의 Controls.Add 순서**: CMMData, NCData, Result, Report, NC, Send, Title 순이다. Title이 마지막에 추가되어 도킹이 가장 먼저 처리된다. 그래서 Title이 위쪽 띠를 차지하고 나머지 Fill 뷰가 남은 영역을 채운다. 이것은 WinForms 도킹 규칙에 따른 추정이다.
- **크기 처리**
  - `OnResize`는 `base.OnResize` 후 `moveSplitter()`를 호출한다.
  - `moveSplitter()`는 `splitContainerMain.Height = ClientSize.Height - (radioBtnMenuMain.Bottom + 10)`로 높이를 정하고 `splitContainerWork.Invalidate()`를 호출한다. 이때 `radioBtnMenuMain.Bottom`은 48이므로 높이는 `ClientHeight-58`이다.
  - `splitContainerMain.SplitterMoved`는 `splitContainerWork.Invalidate()`를 호출한다.
  - FixedPanel 설정 때문에 리사이즈 시 출력창(Main.Panel2)의 높이와 메뉴(Work.Panel1)의 너비는 유지된다.
- **출력창 컨텍스트 메뉴**(`FrmMain_Load`에서 생성)
  - 항목은 7개다: `실행 취소`(textBoxOutput.Undo) / 구분선 / `잘라내기`(Cut) / `복사`(Copy) / `붙여넣기`(Paste) / 구분선 / `저장`(onSaveText).
  - `저장`은 SaveFileDialog를 띄운다. Filter는 `Text File (*.txt)|*.txt|All Files (*.*)|*.*`, 기본 파일명은 `text.txt`이고, 확인하면 `File.WriteAllText(path, textBoxOutput.Text, Encoding.UTF8)`로 쓴다.
- **로그 연결**: `initControls`에서 `OutputLog.AttachTextBox(textBoxOutput)`을 호출한다. 이후 `OutputLog.Write`가 출력창에 `[yyyy-MM-dd HH:mm:ss] 메시지` + 줄바꿈을 추가한다(5장, 4장 참조).

### 1.3 초기화 순서 (FrmMain)

1. 생성자
   - `InitializeComponent()`
   - `BackColor=crBackgroundMainForm`
   - `btnOpenAxisFrm`을 `UseVisualStyleBackColor=false`, `FlatStyle=Flat`, `BackColor=crBgButton`, `FlatAppearance.BorderColor=crBgButton`, `ForeColor=crTextBrightButton`으로 설정
2. `FrmMain_Load`
   - `IniControl.LoadConfigData()`
   - `initControls()`
     - SplitterWidth, FixedPanel, SplitterDistance 설정
     - 출력창 색상 설정, `OutputLog.AttachTextBox`
     - `InitWorkMenus()`: workMenuMain/Report/NC/Send를 생성하고 `splitContainerWork.Panel1`에 추가. `workMenuMain.onOpenedData += WorkMenuMain_onOpenedData`
     - `InitWorkView()`: 뷰 6종과 Title을 생성하고 Panel2에 추가한 뒤 이벤트를 연결한다(1.5절).
   - `radioBtnMenuMain.Checked = true`
   - 컨텍스트 메뉴 생성
   - 제목에 버전 추가
3. `radioBtnMenuMain.Checked = true`는 `radioBtnMenu_CheckedChanged` → `updataAll()`을 일으킨다. 이 동작은 1.4절에서 설명한다.

### 1.4 eMode / eViewMode 와 표시 규칙

- `eMode`: `eMain=0, eReport=1, eNC=2, eSend=3`
- `eViewMode`: `eViewMainCMMData=0, eViewMainNCData=1, eViewMainResult=2, eViewReport=3, eViewNC=4, eViewSend=5`
- 모드는 별도의 전역 변수가 아니라 **상단 라디오 4개 중 Checked인 것**이 곧 현재 모드다. `WorkView_Title.CurrentMode`가 사본을 하나 더 가진다.

모드 전환 경로는 두 가지다.

| 경로 | 동작 |
|---|---|
| ① 사용자가 상단 라디오 클릭 | `radioBtnMenu_CheckedChanged`는 `Checked==true`일 때만 `menuRadioButton.MenuButton_CheckedChanged(sender,e)`와 `updataAll()`을 호출한다. `GlobalEvents`는 거치지 않는다. |
| ② `GlobalEvents.RaiseModeChanged(sender, mode)` | `FrmMain.OnGlobalModeChanged`가 해당 라디오의 `Checked=true`를 설정하고, 그것이 ①과 같은 흐름을 탄다. 호출자는 3곳이다: `WorkView_Title.btnPrev/btnNext`(CurrentMode±1), `WorkMenu_Main.btnMatching_Click`(eReport), `WorkMenu_NC.btnSaveModifyNC_Click`(eSend, 저장 경로가 하나라도 비어 있지 않을 때). |

`updataAll()`은 `updateWorkMenu()`를 먼저, `updateWorkView()`를 나중에 실행한다.

| 현재 모드 | WorkMenu (Panel1) | `workViewTitle.updateControl` | 보이는 WorkView (Panel2, 나머지는 Visible=false) |
|---|---|---|---|
| eMain | workMenuMain만 Visible | `updateControl(eMain)` 후 `SetCheckMainViewMenu(eViewMainCMMData)` | Title의 서브 라디오가 결정한다. 기본은 workViewMainCMMData이고 eViewMainNCData, eViewMainResult도 가능하다. |
| eReport | workMenuReport만 | `updateControl(eReport)` | `WorkView_Title_onViewModeChanged(null, eViewReport)` → workViewReport |
| eNC | workMenuNC만 | `updateControl(eNC)` | eViewNC → workViewNC |
| eSend | workMenuSend만 (위 3개가 아니면 else 분기) | `updateControl(eSend)` | eViewSend → workViewSend |

- `WorkView_Title_onViewModeChanged(sender, viewMode)`는 선택된 뷰만 `Visible=true`로 하고 나머지 5개를 `Visible=false`로 한다. workViewTitle은 대상이 아니라 항상 보인다.
- eMain으로 들어올 때마다 `SetCheckMainViewMenu(eViewMainCMMData)`를 쓴다. 이미 CMMData 라디오가 Checked면 `onViewModeChanged`를 직접 발생시키고, 아니면 `Checked=true`로 이벤트를 유도한다. 그래서 메인에 돌아오면 항상 "측정 데이터" 서브뷰로 초기화된다.
- `workViewMainResult`는 어떤 모드에서도 서브 라디오(`radioBtnMainMenuResult`)가 `Visible=false`라서 UI로 도달할 수 없다(7장).

### 1.5 이벤트 연결 지도 (FrmMain이 중계)

| 발행자.이벤트 | 구독자(FrmMain 핸들러) | 최종 동작 |
|---|---|---|
| `workMenuMain.onOpenedData` (Action) | `WorkMenuMain_onOpenedData` | FrmOpen 표시 후 데이터 로드, 뷰 갱신 |
| `workMenuReport.onReportMenuChangedEvent` (EventHandler\<ReportMemuChangedEventArgs\>) | `workMenuReport_onReportMenuChanged` | `workViewReport.onReportMenuChanged(sender,e)` |
| `workMenuNC.onNCMenuChangedEvent` (EventHandler\<NCMemuChangedEventArgs\>) | `workMenuNC_onNCMenuChanged` | `workViewNC.onNCMenuChanged(sender,e)` |
| `workMenuSend.onSendMenuEvent` (EventHandler) | `workMenuSend_onSendMenuEvent` | `workViewSend.onSend(sender,e)` |
| `workViewReport.onChangedGroupViewReport` (Action\<string\>) | `WorkView_Report_onChangedGroupViewReport` | `workMenuReport.WorkView_Report_onChangedGroupViewReport(groupName)` |
| `workViewTitle.onSendDevice` (Action) | `WorkView_Title_onSendDevice` | `MessageBox.Show("send device : 개발 진행 중")` |
| `workViewTitle.onViewModeChanged` (Action\<object,eViewMode\>) | `WorkView_Title_onViewModeChanged` | 뷰 표시 전환 |
| `GlobalEvents.OnModeChanged` (Action\<object,eMode\>) | `OnGlobalModeChanged` | 해당 라디오 `Checked=true` |
| `btnOpenAxisFrm.Click` | `btnOpenAxisFrm_Click` | `using (new FrmAxisSetting()) ShowDialog()` |

### 1.6 `WorkMenuMain_onOpenedData` (FrmMain)

```
FrmOpen f = new FrmOpen();            // using 없음
if (f.ShowDialog() == OK) {
    clsNCData.LineNumber = f.SelectedOperationName;
    clsNCData.LineName   = clsNCData.LineNumber + f.SelectedColumn;
    clsNCData.UnitNumber = f.SelectedMachineNo;
    clsCMMData.LoadCMMData(f.SelectedCMMDataFilePath);
    clsNCData.LoadTranslationData(f.SelectedCoordinateFilePath, f.SelectedFeatureFilePath);
    clsNCData.openedImageFolderPathName = f.SelectedImageFilePath;
}
workViewMainNCData?.UpdateViewerContents();   // 취소해도 실행
workViewMainCMMData?.UpdateViewerContents();  // 취소해도 실행
```

---

## 2. 클래스별 명세

### 2.1 FrmMain
1. 역할: 메인 창. 모드 라디오, 좌표계 설정 버튼, WorkMenu와 WorkView 호스팅, 출력창.
2. 부모 `Form`, 1318×804.
3. 컨트롤: 1.2절 트리 참조. 눈에 띄는 속성은 아래와 같다.

| 이름 | 형식 | 텍스트 | 위치/크기 | 비고 |
|---|---|---|---|---|
| radioBtnMenuMain/Report/NC/Send | MenuRadioButton | 메인 / 비교 리포트 / NC 비교 / 장비전송 | 1.2절 | Appearance=Button, TextAlign=MiddleCenter, TabStop=true, BackColor(38,38,38), ForeColor(235,235,235), 모두 `CheckedChanged→radioBtnMenu_CheckedChanged` |
| btnOpenAxisFrm | RoundButton | 좌표계 설정 | (1140,8) 170×42 | Anchor Top\|Right, CornerRadius 15, BorderThickness 1, BorderColor DarkGray, Flat, BackColor crBgButton |
| splitContainerMain / splitContainerWork | ColorSplitContainer | - | 1.2절 | SplitterColor(80,80,80), SplitterWidth 2 |
| textBoxOutput | TextBox | - | Dock Fill | 위 참조 |

4. 핸들러
   - `FrmMain_Load`: 1.3절 참조. 호출하는 메서드는 `IniControl.LoadConfigData()`, `IniControl.ReadInteger`, `OutputLog.AttachTextBox`다.
   - `OnResize` / `moveSplitter` / `SplitContainerMain_SplitterMoved`: 1.2절 참조.
   - `radioBtnMenu_CheckedChanged`, `updataAll`, `updateWorkMenu`, `updateWorkView`: 1.4절 참조.
   - `btnOpenAxisFrm_Click`: FrmAxisSetting 모달.
   - `WorkMenuMain_onOpenedData`: 1.6절 참조.
   - `workMenuReport_onReportMenuChanged`, `workMenuSend_onSendMenuEvent`, `workMenuNC_onNCMenuChanged`, `WorkView_Report_onChangedGroupViewReport`: 중계만 한다.
   - `onSaveText`: 출력 텍스트 저장.
5. public 멤버: 생성자 외에 위 중계 핸들러 4개가 public이다. public 이벤트와 속성은 없다.
6. 연결: 1.5절 참조.

### 2.2 FrmOpen
1. 역할: 작업 공정(공정 번호, 열, 가공기 번호)과 측정/보정/이미지 경로를 입력받는 모달 대화상자.
2. 부모 `Form`, ClientSize 982×571, FixedSingle, MaximizeBox/MinimizeBox=false, CenterParent, 제목 `작업 공정 설정`.
3. 컨트롤

| 이름 | 형식 | 텍스트 | 위치/크기 | 비고 |
|---|---|---|---|---|
| groupBox1 | GroupBox | 작업 공정 설정 | (33,12) 918×75 | 아래 3개 콤보와 라벨을 담음 |
| labelOperationName | Label | `공정 번호 : ` | (12,33) | |
| comboBoxOperationName | ComboBox | - | (84,28) 86×20 | Items `40`,`50`,`60`. DropDownStyle 기본값(직접 입력 가능) |
| labelColumn | Label | `열 : ` | (207,33) | |
| comboBoxColumn | ComboBox | - | (242,28) 86×20 | Items `A`,`B`. 직접 입력 가능 |
| labelMachineNo | Label | `가공기 번호 : ` | (366,31) | |
| comboBoxMachineNo | ComboBox | - | (453,28) 86×20 | Items `1`~`10`. 직접 입력 가능 |
| groupBoxCMMData | GroupBox | 측정 데이터 경로 선택 | (33,111) 918×86 | |
| textBoxCMMDataPathName | TextBox | - | (28,18) 867×21 | |
| btnCMMDataFileOpen | Button | 찾아보기 | (728,45) 166×35 | |
| groupBoxTranslation | GroupBox | 보정 데이터 경로 선택 | (33,228) 918×171 | |
| labelCoordinateFile | Label | `좌표보정파일 : ` | (17,23) | |
| textBoxCoordinatePathName | TextBox | - | (112,18) 783×21 | |
| btnCoordinateFileOpen | Button | 찾아보기 | (729,47) 166×35 | |
| labelFeatureFile | Label | `개별보정파일 : ` | (16,106) | |
| textBoxFeaturePathName | TextBox | - | (111,101) 783×21 | |
| btnFeatureFileOpen | Button | 찾아보기 | (729,128) 166×35 | |
| groupBoxImage | GroupBox | 썸네일 이미지 경로 선택 | (33,423) 918×86 | |
| textBoxImagePathName | TextBox | - | (28,18) 867×21 | |
| btnImageFileOpen | Button | 찾아보기 | (728,45) 166×35 | |
| btnOK | Button | 확인 | (717,524) 114×35 | |
| btnCancel | Button | 취소 | (837,524) 114×35 | |
| button1 | Button | DEBUG테스트 | (33,536) 106×23 | `Visible=false` |

4. 핸들러
   - `FrmOpen_Load`: 세 콤보에 항목이 있으면 `SelectedIndex=0`. 공정 콤보의 `SelectedIndexChanged`가 발생하여 `setOperationPathName("40")`이 호출된다.
   - `comboBoxOperationName_SelectedIndexChanged` → `setOperationPathName(comboBoxOperationName.Text)`
     - `IniControl.dicSectionConfig["DefaultFolderPath"]`가 있으면 키 `{공정}_CMMFolder`, `{공정}_CoordinateFolder`, `{공정}_FeatureFolder`, `{공정}_ImageFolder`가 존재할 때만 각각 해당 텍스트박스 4개에 값을 채운다.
     - 키가 없으면 텍스트박스는 이전 값을 유지한다.
   - `comboColumn_SelectedIndexChanged`: 빈 핸들러.
   - `btnCMMDataFileOpen_Click`
     - `openFileDialog(tb, "측정 데이터 파일 열기", "Text files (*.txt)|*.txt|All files (*.*)|*.*")`
   - `btnCoordinateFileOpen_Click`
     - 제목 `좌표를 보정할 데이터 파일 열기`, 필터 `All files (*.*)|*.*`
   - `btnFeatureFileOpen_Click`
     - 제목 `개별 형상을 보정할 데이터 파일 열기`, 필터 `All files (*.*)|*.*`
   - `openFileDialog(TextBox tb, string title, string filter)`
     - OpenFileDialog를 설정한다: FilterIndex=1, Multiselect=false, CheckFileExists=true, CheckPathExists=true.
     - tb.Text가 공백이 아니고 **파일이 존재**하면 `Directory.SetCurrentDirectory(해당 폴더)`로 프로세스 작업 디렉터리를 바꾸고, InitialDirectory와 FileName을 채운다.
     - **폴더가 존재**하면 `SetCurrentDirectory(폴더)`, InitialDirectory=폴더, FileName=""로 한다.
     - `ShowDialog(this)`가 OK면 `tb.Text=FileName`.
   - `btnImageFileOpen_Click`: FolderBrowserDialog. `Description="썸네일 폴더를 선택하세요"`. 현재 텍스트가 존재하는 폴더면 SelectedPath로 지정한다. OK면 텍스트박스에 설정한다.
   - `btnOK_Click`: 검증 순서는 CMM → 좌표 → 개별 → 이미지다. 문구는 4장 참조.
     - 앞의 3개는 `IsNullOrEmpty(text) || !File.Exists(text)`면 MessageBox를 띄우고 해당 텍스트박스에 포커스+전체선택(`focusAndSelectAll`)한 뒤 `return`한다.
     - 이미지는 같은 조건에서 `OutputLog.Write`만 하고 계속 진행한다.
     - 통과하면 `DialogResult=OK; Close()`.
   - `btnCancel_Click`: `DialogResult=Cancel; Close()`.
   - `button1_Click`(숨김 디버그): CMM 텍스트에 "40"이 있으면 파일명 `OP40A-1.txt`, `O7513`, `O7013`을, "50"이 있으면 `OP50A-6.txt`, `O_7513.SPF`, `O_7013.SPF`를, 그 외에는 `OP60A-1.txt`, `O_7513.SPF`, `O_7013.SPF`를 쓴다. 각 텍스트박스 끝에 `"\\" + 파일명`을 덧붙인다.
5. public 속성(읽기 전용)
   - `SelectedCMMDataFilePath`, `SelectedImageFilePath`, `SelectedCoordinateFilePath`, `SelectedFeatureFilePath`는 각 텍스트박스의 Text를 반환한다.
   - `SelectedOperationName`, `SelectedColumn`, `SelectedMachineNo`는 각 콤보의 Text를 반환한다.
6. 연결: FrmMain만 생성한다(1.6절). DialogResult로 OK/Cancel을 구분한다.

### 2.3 FrmOpenNetwork
1. 역할: 빈 껍데기 폼(네트워크 열기 용도로 추정). 프로젝트 내 어디서도 생성하지 않는다.
2. 부모 `Form`, 800×450, CenterParent, 제목 `FrmOpenNetwork`. 컨트롤은 없다.
3. 컨트롤 없음.
4. 핸들러 없음.
5. public 속성 `SelectedCMMDataFilePath`, `SelectedNCDataFilePath`는 모두 `""`를 반환한다.
6. 연결 없음.

### 2.4 FrmAxisSetting
1. 역할: 라인번호별, 그룹별로 CMM 축을 NC 축으로 매핑하고 부호 반전 여부를 Config.ini에 저장하는 대화상자.
2. 부모 `Form`, ClientSize 405×443, FixedSingle, MaximizeBox/MinimizeBox=false, TopMost=true, 제목 `축 설정`. 생성자에서 `BackColor=crWorkMenuBgColor`, `Padding=0`, `StartPosition=CenterParent`도 설정한다. `Dock=Fill`도 설정하지만 최상위 폼이라 효과는 확인하지 못했다(추정: 무효).
3. 컨트롤

| 이름 | 형식 | 텍스트 | 위치/크기 | 비고 |
|---|---|---|---|---|
| groupBox1 | GroupBox | 라인번호 및 그룹 | (12,12) 143×403 | ForeColor ControlLightLight |
| label6 | Label | `라인번호:` | (12,28) | |
| cmbConfigNCFiles | ComboBox | - | (69,24) 56×20 | DropDownList. 디자이너 항목 X,Y,Z는 Load에서 교체됨 |
| label4 | Label | 그룹 목록 | (12,59) | |
| lsbGroupName | ListBox | - | (14,83) 111×304 | 폰트 굴림 11, ItemHeight 15 |
| groupBoxSetCMMAxis | GroupBox | 측정 데이터 축 설정 | (161,12) 236×153 | |
| label1 / comboBoxX | Label / ComboBox | X축 | (24,39) / (58,36) 76×20 | DropDownList, 항목 `X,-X,Y,-Y,Z,-Z` |
| label2 / comboBoxY | Label / ComboBox | Y축 | (24,80) / (58,77) | 위와 같음 |
| label3 / comboBoxZ | Label / ComboBox | Z축 | (24,121) / (58,118) | 위와 같음 |
| label5 | Label | 보정값 부호 반대 | (133,17) | |
| ckbXInvertSign / ckbYInvertSign / ckbZInvertSign | CheckBox | (텍스트 없음) | (174,39) / (174,80) / (174,121) | AutoSize |
| checkBoxApplyAll | CheckBox | 모두 적용 | (320,171) | |
| btnApply | RoundButton | 좌표계 적용 | (187,204) 167×46 | 생성자에서 Flat, BackColor crBgButton 적용 |
| btnClose | RoundButton | 닫기 | (187,369) 167×46 | 위와 같음 |

4. 핸들러
   - `FrmAxisSetting_Load`: `InitControlItems()`, `InitLineNumberCombobox()`
   - `InitControlItems`: `IniControl.dicSectionConfig["Option"]["NCFiles"].ToString().Split(',')` 결과로 `cmbConfigNCFiles.Items`를 비우고 다시 채운다. Trim은 하지 않는다. 키가 없으면 예외가 난다(추정: KeyNotFoundException).
   - `InitLineNumberCombobox`: `strNowLineNumber=clsNCData.LineNumber`. 콤보에 있으면 그것을 선택한다.
   - `cbbConfigNCFiles_SelectedIndexChanged`: `InitGroupNameListbox()` 후 X/Y/Z 콤보 `SelectedIndex=-1`.
   - `InitGroupNameListbox`: `dicSectionConfig[선택 라인]`의 **키 전부**를 `lsbGroupName`에 넣는다.
   - `lsbGroupName_SelectedIndexChanged`: 값 문자열을 `,`로 분리한다. `[0..2]`는 X/Y/Z 콤보의 SelectedItem, `[3..5]`는 `bool.Parse`로 체크박스에 반영한다.
   - `btnApply_Click`:
     - 라인이 선택되지 않았으면 MessageBox(4장)
     - `SaveSelectedValue()`가 false면 조용히 종료
     - 성공하면 메모리 사전 `dicSectionConfig[라인][그룹]`도 같은 값 문자열로 갱신한다. `모두 적용`이면 목록 전체, 아니면 선택된 그룹만 갱신한다.
     - 성공 메시지는 없다.
   - `SaveSelectedValue`:
     - 라인 미선택이거나 X/Y/Z 중 하나라도 미선택이면 조용히 false
     - `clsCommon.HasDuplicateIgnoringSign(x,y,z)`가 true면 MessageBox(4장) 후 false
     - 파일은 `Application.StartupPath + "\\Config.ini"`다.
     - 섹션은 선택 라인이고, 값은 `"{X},{Y},{Z},{True|False},{True|False},{True|False}"`다(`bool`을 문자열에 결합하므로 대문자 시작 `True/False`).
     - `모두 적용`이면 목록의 모든 그룹 키에 대해, 아니면 선택된 그룹 키 하나에 대해 `IniControl.WritePrivateProfileString(섹션, 키, 값, 파일)`을 호출한다.
     - 모두 적용이 아닌데 그룹 미선택이면 조용히 false.
   - `btnClose_Click`: `Close()`.
5. public 멤버: 생성자만 있다.
6. 연결: FrmMain.btnOpenAxisFrm이 `ShowDialog`한다. 쓴 값은 `WorkMenu_Main.GetGroupAxis`가 읽는다(2.9절).

### 2.5 FrmSaveReport
1. 역할: NC 파일에 저장할 공정 그룹과 형상을 트리 체크박스로 선택한다.
2. 부모 `Form`, ClientSize 259×450, CenterParent, 제목 `FrmSaveReport`(기본 제목 그대로).
3. 컨트롤

| 이름 | 형식 | 텍스트 | 위치/크기 | 비고 |
|---|---|---|---|---|
| labelTitle | Label | 저장하지 않을 항목을 선택 해제하세요. | (12,33) | AutoSize |
| treeViewReport | TreeView | - | (12,57) 231×298 | CheckBoxes=true |
| checkBoxApplyAllCheck | CheckBox | 모두 선택/해제 | (14,371) | |
| btnSave | Button | 적용 | (75,395) 100×43 | 취소 버튼 없음 |

4. 핸들러
   - `FrmSaveReport_Load` → `InitTree()`
     - `AfterCheck`를 연결한다.
     - `clsNCData.dicOperationGroup`의 각 항목마다 루트 노드를 만든다: Text=키, Checked=`group.IsSave`, Tag=그룹 객체.
     - 자식 노드는 `feature.CmmErrorThresholdList.Count>0`인 형상만 추가한다: Text=`feature.ID`, Checked=`feature.IsSave`, Tag=Feature.
     - 루트는 `group.CmmErrorThresholdList.Count>0 || 자식수>0`일 때만 트리에 추가한다.
     - 마지막에 `ExpandAll()`.
   - `treeViewReport_AfterCheck`: `_internalCheck` 가드를 쓴다. `SelectedNode=e.Node`로 하고, **루트 노드가 해제**되면 자식을 모두 해제한다. 체크 시에는 자식을 따라 체크하지 않으며, 자식이 바뀌어도 부모는 변하지 않는다.
   - `checkBoxApplyAllCheck_CheckedChanged` → `CheckAllNodes(nodes, Checked)`로 전 노드를 재귀 설정한다.
   - `btnSave_Click` → `SaveAllNodes`: 노드 Tag가 `clsNCData.clsOperationGroup`이면 `IsSave=node.Checked`, `clsNCData.Feature`면 `feature.IsSave=node.Checked`로 쓴다. 이어서 `DialogResult=OK; Close()`.
5. public 멤버: 생성자만 있다.
6. 연결: `WorkMenu_NC.roundButtonSetting_Click`이 `new FrmSaveReport().ShowDialog()`를 호출한다. OK면 `NCUpdater.Update()`와 `select()`를 실행한다. `IsSave` 플래그는 `NCUpdater`가 읽는다(소스에서 `feature.IsSave`와 `value.IsSave` 사용 확인).

### 2.6 WorkMenu_Main
1. 역할: 메인 모드의 좌측 메뉴. 데이터 열기, 각도별 계산 포함 공정 선택, 매칭 실행.
2. 부모 `UserControl`, 304×644. 생성자에서 `BackColor=crWorkMenuBgColor`, `Dock=Fill`, `Padding=0`, `BorderStyle=None`을 설정한다.
3. 컨트롤

| 이름 | 형식 | 텍스트 | 위치/크기 | 비고 |
|---|---|---|---|---|
| labelWorkMenuMain | Label | 데이터 | Dock Top, 304×50 | FixedSingle 테두리, 가운데 정렬, ForeColor crTextBrightButton |
| btnOpen | RoundButton | 데이터 열기 | (62,63) 175×46 | Flat, BackColor crBgButton, CornerRadius 15, BorderThickness 1 |
| groupBoxSelect | GroupBox | 각도별 계산 포함 공정 선택 | (28,115) 254×463 | ForeColor 밝은색 |
| labelAngleGroup | Label | 각도 | (23,27) | |
| comboBoxAngleGroup | ComboBox | - | (25,52) 194×20 | DropDownList |
| checkedListBoxOperation | CheckedListBox | - | (25,88) 194×324 | CheckOnClick=true |
| btnMatching | RoundButton | 매칭 실행 | (62,584) 175×46 | 위와 같음 |

   - **Resize 레이아웃**(`WorkMenu_Main_Resize`, 여백 10)
     - `btnMatching`은 가로 중앙, 하단은 `ClientHeight - btnMatching.Height - 10`.
     - `btnOpen.Left`는 btnMatching과 동일.
     - `groupBoxSelect`는 Left=10, Width=`ClientWidth-20`, Top=`btnOpen.Bottom+10`, Height=`btnMatching.Top-10-Top`.
     - 라벨, 콤보, 체크리스트의 Left는 10이다.
     - 콤보와 체크리스트의 Width는 `groupBox.Width - Left - 10`이다.
     - 체크리스트의 Height는 `groupBox.Height - 10 - checkedListBoxOperation.Top`이다.
4. 핸들러
   - `btnOpen_Click`
     - `onOpenedData?.Invoke()`를 호출한다. FrmMain이 FrmOpen을 열고 데이터를 로드한다.
     - 반환값이 없으므로 취소 여부와 관계없이, `clsNCData.dicOperationGroup.Count>0 && clsCMMData.dicFeatures.Count>0`이면 `clsNCData.MappingNCDataWithCMMData()` → `updateAngleGroupUI()`를 실행한다.
   - `updateAngleGroupUI`: 콤보와 체크리스트를 비우고, `clsNCData.dicAngleGroup`의 키를 콤보에 넣은 뒤 첫 항목을 선택한다.
   - `comboBoxAngleGroup_SelectedIndexChanged`: 선택 각도 그룹의 `OperationKeyList`를 순회한다.
     - `op = dicOperationGroup[operationKey.OpName]`
     - `angle = string.IsNullOrEmpty(op.AngleA) ? op.AngleB : op.AngleA`
     - 항목 문자열은 `clsNCData.CombineOPNameHoleChart(OpName, op.MachiningType, angle, op.GroupCuttingNo)`
     - 체크 상태는 `operationKey.CalcInAngle`
   - `checkedListBoxOperation_ItemCheck`: 항목 문자열을 `_`로 split한 `[0]`을 OpName으로 보고, 선택된 각도 그룹의 `OperationKeyList`에서 같은 OpName의 `CalcInAngle = (NewValue==Checked)`로 설정한다.
   - `btnMatching_Click`
     - 가드: `dicOperationGroup.Count>0 && dicFeatures.Count>0`이 아니면 MessageBox(4장).
     - 각 `dicOperationGroup` 항목마다 `GetGroupAxis(key, ref AxisIsInvertSign)`를 호출한다. null이면 즉시 `return`한다. 그 전에 처리된 그룹은 이미 설정되어 있다.
     - 성공하면 `value.SetAxisOperation(axis[0],axis[1],axis[2])`와 `value.SetAxisOperationInvertSign(inv[0],inv[1],inv[2])`를 호출한다.
     - 루프가 끝나면 `clsNCData.ComputeMatchDataAngleGroup()` → `GlobalEvents.RaiseModeChanged(this, eMode.eReport)` → `clsNCData.ComputeStepCount = 1` 순으로 실행한다. 즉 StepCount는 모드 전환 **이후** 대입된다.
   - `GetGroupAxis(groupName, ref bool[])`
     - `clsNCData.LineNumber`가 비어 있으면 **메시지 없이** null.
     - `IniControl.dicSectionConfig`에 라인 섹션이 없거나, 그룹 키가 없거나, split 결과가 6개 미만이거나, 앞 3개 중 `""`가 있거나, 중복 축이면 MessageBox 후 null(4장).
     - 문자열은 `X,-X,Y,-Y,Z,-Z`를 `Axis.eX, eMinusX, eY, eMinusY, eZ, eMinusZ`로 변환한다. 매칭되지 않는 문자열은 default 분기가 없어 `Axis.None`으로 남는다.
     - `[3..5]`는 `bool.Parse`한다.
   - `roundButtonApply_Click`, `WorkMenu_Main_Load`: 빈 핸들러다.
5. public 멤버: 이벤트 `onOpenedData`(Action).
6. 연결: FrmMain이 `onOpenedData`를 구독한다. `GlobalEvents.RaiseModeChanged`를 호출한다. 읽는 정적 데이터는 `clsNCData.dicAngleGroup`, `dicOperationGroup`, `LineNumber`, `clsCMMData.dicFeatures`, `IniControl.dicSectionConfig`다.

### 2.7 WorkMenu_Report
1. 역할: 비교 리포트 모드의 좌측 메뉴. 공정과 형상 필터, 각도별 포함 공정 및 형상 선택, 공정매칭과 개별형상매칭 실행.
2. 부모 `UserControl`, 315×615. 생성자에서 WorkMenu_Main과 동일하게 `BackColor`, `Dock=Fill`, `Padding=0`, `BorderStyle=None`을 설정한다.
3. 컨트롤

| 이름 | 형식 | 텍스트 | 위치/크기 | 비고 |
|---|---|---|---|---|
| labelWorkMenuReport | Label | 필터 | Dock Top, 315×50 | FixedSingle, 가운데 정렬 |
| labelOperation | Label | 공정 | (16,73) | |
| comboBoxOperation | ComboBox | - | (51,69) 213×20 | 생성자에서 폰트 크기 12, DropDownList, Height=30, BackColor=메뉴 배경, ForeColor 밝은색 |
| labelFeature | Label | 형상 | (16,108) | |
| comboBoxFeature | ComboBox | - | (51,104) 213×20 | 위와 동일 설정. 항목은 `ComboBoxItem` |
| groupBoxSelect | GroupBox | 각도별 계산 포함 공정 선택 | (30,142) 254×388 | |
| labelAngleGroup | Label | 각도 | (23,27) | |
| comboBoxAngleGroup | ComboBox | - | (25,52) 194×20 | DropDownList |
| checkedListBoxOperation | CheckedListBox | - | (25,89) 194×292 | CheckOnClick. 항목은 `CheckedItem` 객체 |
| btnOperationMatching | RoundButton | 공정매칭 | (18,552) 102×46 | BorderThickness 2 |
| btnFeatureMatching | RoundButton | 개별형상매칭 | (147,552) 102×46 | BorderThickness 2, **Visible=false** |

   - **내부 클래스**
     - `CheckedItem`: `Text`, `IsFeature`, `OpName`, `FeatureID`. 기본값은 `""`, `""`, `""`, `false`. `ToString()`은 Text.
     - `ReportMemuChangedEventArgs(opName, featureID, feature)`: `Operation`, `FeatureID`, `Feature`(clsNCData.Feature). 모두 private set.
   - **Resize 레이아웃**(`WorkMenu_Report_Resize`)
     - `btnFeatureMatching`이 숨겨져 있으면 `btnOperationMatching`을, 보이면 `btnFeatureMatching`을 가로 중앙, 하단은 `ClientHeight-버튼높이-10`에 둔다.
     - `groupBoxSelect`는 Left=10, Width=`ClientWidth-20`, Top=`comboBoxFeature.Bottom+10`, Height=`btnOperationMatching.Top-10-Top`이다. 기준이 항상 btnOperationMatching이다.
     - 내부 컨트롤 레이아웃은 WorkMenu_Main과 동일하다.
4. 핸들러
   - `WorkMenu_Report_VisibleChanged`: Visible이 되면 `updateOperationUI()`.
   - `updateOperationUI`
     - 공정 콤보를 비우고 `"전체"` + `dicOperationGroup` 키들을 채운다.
     - `SelectedIndex=0`으로 `comboBoxOperation_SelectedIndexChanged`를 일으킨다.
     - 이어서 `updateAngleGroupUI()`를 호출한다. 각도 콤보는 `dicAngleGroup` 키로 채우고 첫 항목을 선택한다.
   - `comboBoxOperation_SelectedIndexChanged` → `updateFeatureUI()`
     - 형상 콤보를 비우고 `ComboBoxItem{Text="전체", Tag=null}`을 추가한다.
     - 공정 인덱스가 0보다 크면 `dicOperationGroup[공정].Features`를 `ComboBoxItem{Text=feature.ID, Tag=feature}`로 추가한다.
     - `SelectedIndex=0`.
   - `comboBoxFeature_SelectedIndexChanged`: `RaiseMenuSelectEvent(공정콤보.Text, 형상.Text, feature)`. Tag가 Feature이고 `feature.RefCMMDataFeatureList.Count>0`일 때만 feature를 넘기고, 아니면 null을 넘긴다.
   - `WorkView_Report_onChangedGroupViewReport(groupName)`(public): 공정 콤보에서 groupName의 인덱스를 찾는다. 이미 그 공정이 선택되어 있고 형상 인덱스가 0보다 크면 형상만 0으로, 아니면 공정 콤보 선택을 변경한다. 이름이 없거나 빈 문자열이면 무시한다.
   - `btnOperationMatching_Click`
     - `clsNCData.ComputeMatchDataOperationGroup()`
     - `initCheckedListBoxFeatureAll()`: 각 형상의 `CorrectedResultList`에서 `IsErrorMeasurementAngle`, `IsErrorMeasurementCoordinate`, `IsErrorMeasurementFeature` 중 하나라도 true이거나 `!CorrectedResultOK`가 하나라도 있으면 `feature.IsFeatureCorrection=true`.
     - `updateOperationUI()`
     - `clsNCData.ComputeStepCount = 2`
   - `btnFeatureMatching_Click`: `clsNCData.ComputeTranslationFeature()` → `updateOperationUI()` → `clsNCData.ComputeStepCount = 3`.
   - `comboBoxAngleGroup_SelectedIndexChanged`: 체크리스트를 비우고, 선택 각도 그룹의 각 OperationItem마다 다음을 수행한다.
     1. 공정 항목: `CheckedItem{Text=CombineOPNameHoleChart(OpName, MachiningType, 각도그룹키, GroupCuttingNo), IsFeature=false, OpName}`을 추가하고 `CalcInOperation`으로 체크한다. 이 메서드는 각도 인자로 **각도 그룹 키(콤보 텍스트)**를 넘긴다(WorkMenu_Main은 `AngleA/AngleB`를 넘김).
     2. `isActiveFeatureMatching()`이 true면 `btnFeatureMatching`을 보이고 `btnOperationMatching`을 숨긴 뒤(전환 시 `WorkMenu_Report_Resize(null,null)`) `addCheckedListBoxFeature(OpName)`으로 형상 항목을 들여쓰기로 추가한다. false이고 FeatureMatching 버튼이 보이는 상태면 반대로 복귀한다.
     - `isActiveFeatureMatching()`은 어느 공정 그룹이든 `clsCommon.IsValidValue(TranslationCMMX/Y/Z)` 중 하나가 true인지를 본다.
   - `addCheckedListBoxFeature(opName)`: 형상별 항목 `CheckedItem{Text="   "+ID+접미사, IsFeature=true, OpName, FeatureID}`를 추가하고 `feature.IsFeatureCorrection`으로 체크한다. 접미사는 3.4절 참조.
   - `checkedListBoxOperation_ItemCheck`: 항목이 공정이면 해당 각도그룹 OperationItem의 `CalcInOperation=체크값`으로 하고, `checkedListBoxFeatures(index, 체크값)`로 바로 아래 연속된 형상 항목을 같은 체크 상태로 맞춘다. 형상이면 `setFeatureCorrection(OpName, FeatureID, 체크값)`으로 `feature.IsFeatureCorrection`을 설정한다.
5. public 멤버: 이벤트 `onReportMenuChangedEvent`(EventHandler\<ReportMemuChangedEventArgs\>), 메서드 `WorkView_Report_onChangedGroupViewReport(string)`, 중첩 public 클래스 `CheckedItem`, `ReportMemuChangedEventArgs`. protected virtual `RaiseMenuSelectEvent`.
6. 연결: FrmMain이 이벤트를 구독해 `workViewReport.onReportMenuChanged`로 전달한다. `workViewReport`의 NG 콤보 선택이 `WorkView_Report_onChangedGroupViewReport`로 되돌아온다.

### 2.8 WorkMenu_NC
1. 역할: NC 비교 모드의 좌측 메뉴. 공정과 필터 선택, 저장 항목 설정, 변경 NC 저장.
2. 부모 `UserControl`, 306×581. 생성자 공통 설정은 위와 같다(`BackColor`, `Dock=Fill`, `Padding=0`, `BorderStyle=None`).
3. 컨트롤

| 이름 | 형식 | 텍스트 | 위치/크기 | 비고 |
|---|---|---|---|---|
| labelWorkMenuNC | Label | 옵션 | Dock Top, 306×50 | FixedSingle |
| labelOperation | Label | 공정 | (16,77) | |
| comboBoxOperation | ComboBox | - | (18,102) 194×20 | 폰트 12, DropDownList, Height=30 |
| labelFilter | Label | 필터 | (16,154) | |
| comboBoxFilter | ComboBox | - | (18,179) 194×20 | 폰트 12, DropDownList. 항목은 **Load에서 추가**: `좌표계수정파일`, `개별형상수정파일`, 인덱스 0 선택 |
| btnSetting | RoundButton | 저장 항목 설정 | (60,455) 175×46 | BorderThickness 2 |
| btnSaveModifyNC | RoundButton | 변경 NC 저장 | (60,527) 175×46 | BorderThickness 2 |

   - **Resize**
     - `btnSaveModifyNC`는 가로 중앙, 하단 여백 10.
     - `btnSetting`은 Left, Width, Height를 btnSaveModifyNC와 같게 하고 Top=`btnSaveModifyNC.Top - 10 - btnSaveModifyNC.Height`.
4. 핸들러
   - `WorkMenu_NC_VisibleChanged`: Visible이면 `updateOperationUI()`. `"전체"` + `dicOperationGroup` 키를 채우고 인덱스 0을 선택한다.
   - `comboBoxOperation_SelectedIndexChanged`, `comboBoxFilter_SelectedIndexChanged` → `select()`: 공정 콤보의 SelectedItem이 null이 아니면 `RaiseMenuSelectEvent(공정문자열, 필터인덱스)`.
   - `btnSaveModifyNC_Click`: `NCUpdater.SaveNCFile()`을 호출한다. 이후 `NCUpdater.LastSaveCoordinateFilePathName` 또는 `LastSaveFeatureFilePathName`이 비어 있지 않으면 `GlobalEvents.RaiseModeChanged(this, eMode.eSend)`.
   - `roundButtonSetting_Click`(저장 항목 설정): `new FrmSaveReport().ShowDialog()==OK`면 `NCUpdater.Update()` 후 `select()`로 뷰를 갱신한다.
5. public 멤버: 이벤트 `onNCMenuChangedEvent`(EventHandler\<NCMemuChangedEventArgs\>). 중첩 클래스 `NCMemuChangedEventArgs(opName, index)`는 `Operation`, `FilterIndex`를 가진다.
6. 연결: FrmMain이 이벤트를 구독해 `workViewNC.onNCMenuChanged`로 전달한다. FrmSaveReport를 띄운다.

### 2.9 WorkMenu_Send
1. 역할: 장비전송 모드의 좌측 메뉴. 전송 대상 정보 표시와 전송 버튼.
2. 부모 `UserControl`, 324×643. 생성자에서 공통 설정과 라벨 ForeColor를 지정한다.
3. 컨트롤

| 이름 | 형식 | 텍스트 | 위치 |
|---|---|---|---|
| labelWorkMenuSend | Label | 장비 | Dock Top, 324×50, FixedSingle |
| labelName / labelNameValue | Label | `보정 공정 :` / `Value` | (20,80) / (40,106) |
| labelAddress / labelAddressValue | Label | `전송 경로 : ` / `Value` | (20,132) / (40,158) |
| labelTranslationResult / labelTranslationResultValue | Label | `보정 결과 : ` / `Value` | (20,184) / (40,210) |
| labelCMMFile / labelCMMFileValue | Label | `측정 파일 : ` / `Value` | (20,236) / (40,262) |
| btnSend | RoundButton | 전송하기 | (74,578) 175×46, BorderThickness 2 |

   - **Resize**: btnSend가 가로 중앙, 하단 여백 10.
4. 핸들러
   - `labelAddress_VisibleChanged`: **UserControl이 아니라 `labelAddress`의 VisibleChanged**에 연결되어 있다. 부모 표시 전환 시 자식에게도 전파되므로 동작한다. Visible이면 `updateUI()`.
   - `updateUI`
     - `clsNCData.LineName` 또는 `clsNCData.UnitNumber`가 비어 있으면 값 라벨 4개를 `""`로 한다.
     - 아니면 `labelNameValue = "0" + LineName + "-" + UnitNumber`로 한다.
     - `labelAddressValue = IniControl.GetSectionConfig("ResultFile","Address")`로 한다. 설정 파일의 값이 화면에 그대로 표시된다.
     - `labelTranslationResultValue = $"전체 : {TotalcomputedCount}, 성공 : {total-(NG+Error)}, 실패 : {NGcomputedCount+ErrorcomputedCount}"`로 한다.
     - `labelCMMFileValue = NCUpdater.SavedCMMFilePathName`.
   - `btnSend_Click`: `clsNCData.ComputeStepCount==0`이면 MessageBox, `!clsNCData.IsSaveTranslationFile`이면 MessageBox(4장). 둘 다 아니면 `RaiseSendMenuEvent()`.
5. public 멤버: 이벤트 `onSendMenuEvent`(EventHandler).
6. 연결: FrmMain이 구독해 `workViewSend.onSend`를 호출한다.

### 2.10 WorkView_Title
1. 역할: 작업 영역 상단 띠. 현재 모드 캡션, 메인 모드의 서브뷰 라디오, 이전/다음 버튼.
2. 부모 `UserControl`, 825×48, `BorderStyle=FixedSingle`. 생성자에서 `BackColor=crWorkViewerTitleBgColor`(44,44,44), `ForeColor=crWorkViewerTitleTextColor`(144,144,144). FrmMain이 `Dock=Top`으로 둔다.
3. 컨트롤

| 이름 | 형식 | 텍스트 | 위치/크기 | 비고 |
|---|---|---|---|---|
| labelCaption | Label | (기본 `label1`, 모드별로 교체) | (12,18) | 폰트 굴림 9.75 Bold, AutoSize |
| radioBtnMainMenuCMMData | MenuRadioButton | 측정 데이터 | (96,5) 102×36 | |
| radioBtnMainMenuNCData | MenuRadioButton | NC 데이터 | (204,5) 102×36 | |
| radioBtnMainMenuResult | MenuRadioButton | 비교 결과 | (312,5) 102×36 | 어떤 모드에서도 Visible=false |
| btnPrev | RoundButton | Prev (모드별 교체) | (557,6) 123×36 | BorderThickness 2 |
| btnNext | RoundButton | Next (모드별 교체) | (686,6) 123×36 | BorderThickness 2 |

   - **Resize**(`WorkView_Title_Resize`): `btnNext`는 `(ClientWidth - 폭 - 10, 세로 중앙)`, `btnPrev`는 `(btnNext.Left - btnPrev.Width - 5, 세로 중앙)`.
   - **모드별 `updateControl(eMode)`** (public). 아래 표에 없는 항목은 이전 상태를 유지한다.

| 모드 | labelCaption | btnPrev | btnNext 텍스트 | CMMData/NCData/Result 라디오 Visible |
|---|---|---|---|---|
| eMain | `View : ` | Visible=false | `비교 리포트` | true / true / false |
| eReport | `오차 비교 ` | Visible, 텍스트 `메인` | `NC 비교` | false / false / false |
| eNC | `NC 데이터 오차 보정 비교 ` | Visible, 텍스트 `비교 리포트` | `장비 전송` | false / false / false |
| eSend | `장비 전송 시작 ` | Visible=false | **변경 안 함**(이전 모드의 텍스트가 남음) | false / false / false |

4. 핸들러
   - `WorkView_Title_Load`: `radioBtnMainMenuCMMData.Checked=true`.
   - `btnPrev_Click`: `CurrentMode != eMain`이면 `GlobalEvents.RaiseModeChanged(this, CurrentMode-1)`.
   - `btnNext_Click`: `CurrentMode < eSend`면 `RaiseModeChanged(this, CurrentMode+1)`. 아니면 `onSendDevice?.Invoke()`.
   - 서브 라디오 3개의 `CheckedChanged`는 Checked일 때 `changeMainViewMenu(해당 eViewMode)`를 호출하고, 이것이 `onViewModeChanged?.Invoke(this, mode)`를 발생시킨다.
   - `SetCheckMainViewMenu(eViewMode)`(public): eViewMainCMMData, eViewMainNCData, eViewMainResult만 처리한다. 해당 라디오가 이미 Checked면 이벤트를 직접 발생시키고, 아니면 `Checked=true`로 이벤트를 유도한다.
5. public 멤버: 필드 `eMode CurrentMode`, 이벤트 `onSendDevice`(Action), `onViewModeChanged`(Action\<object,eViewMode\>), 메서드 `updateControl(eMode)`, `SetCheckMainViewMenu(eViewMode)`.
6. 연결: FrmMain이 두 이벤트를 구독한다. `GlobalEvents.RaiseModeChanged`를 호출한다.

### 2.11 WorkView_MainCMMData
1. 역할: 측정(CMM) 데이터의 형상 목록과 선택 형상의 측정 항목 표.
2. 부모 `UserControl`, 860×540. 생성자에서 `BackColor=crWorkViewerBgColor`. FrmMain이 `Dock=Fill`로 둔다.
3. 컨트롤

| 이름 | 형식 | 위치/크기 | 속성 |
|---|---|---|---|
| listViewFeature | ListView | 디자이너 (48,46) 121×470 → Resize에서 (10,10), 폭 200, 높이 `ClientHeight-20` | 폰트 굴림 9.75, MultiSelect=false, HideSelection=false, View=Details, HeaderStyle=None, FullRowSelect, BackColor crWorkViewerBgColor, ForeColor crTextBrightButton. 열 1개(텍스트 `""`, 가운데 정렬, 폭=`ClientSize.Width-20`) |
| dgvDetail | DataGridView | 디자이너 (191,46) 633×470 → Resize에서 Left=`list.Right+10`, Width=`ClientWidth - list.Right - 20`, Top=10, Height=list 높이 | 3.2절 참조 |

4. 핸들러
   - `WorkView_MainCMMData_Load` → `UpdateViewerContents()`
   - `UpdateViewerContents()`: 리스트 항목을 비우고 `clsCMMData.dicFeatures.Values`를 순회해 `listViewFeature.Items.Add(value.ID + value.Description).Tag = value`. dgv는 비우지 **않는다**.
   - `listViewFeature_SelectedIndexChanged`: 선택 항목의 Tag가 `clsCMMData.Feature`이면 `changeMeasurementList(feature)`로 dgv를 비우고 `feature.Measurements` 순서대로 한 행씩 추가한다.
5. public 멤버: `UpdateViewerContents()`.
6. 연결: FrmMain이 데이터 로드 후 호출한다.

### 2.12 WorkView_MainNCData
1. 역할: 원본 NC 코드를 읽기 전용으로 표시한다.
2. 부모 `UserControl`, 860×540, `BackColor=crWorkViewerBgColor`.
3. 컨트롤: `richTextBoxNC`(RichTextBox) Dock Fill, BorderStyle None, ReadOnly=true, WordWrap=false, BackColor crWorkViewerBgColor, ForeColor crTextBrightButton.
4. 핸들러
   - `WorkView_MainNCData_Load` → `UpdateViewerContents()`
   - `UpdateViewerContents()`: `clsNCData.listOriginalGCodeLine.Count<=0`이면 아무것도 하지 않고 반환한다(기존 내용 유지). 아니면 `richTextBoxNC.Clear()` 후 각 줄을 `AppendLine`으로 합쳐 Text로 넣고, 커서를 0으로 옮겨 `ScrollToCaret()`한다.
5. public 멤버: `UpdateViewerContents()`.
6. 연결: FrmMain이 데이터 로드 후 호출한다.

### 2.13 WorkView_MainResult
1. 역할: 자리표시자. `checkBox1`(Text `Main Result`, (216,157)) 하나만 있다.
2. 부모 `UserControl`, 750×513. 생성자는 `InitializeComponent()`만 호출한다. 테마 색을 적용하지 않는다.
3. 컨트롤: `checkBox1`(CheckBox, `Main Result`).
4. 핸들러 없음.
5. public 멤버 없음.
6. 연결: FrmMain이 생성하고 Panel2에 추가한다. 서브 라디오 `radioBtnMainMenuResult`가 항상 숨김이라 UI로 표시되지 않는다.

### 2.14 WorkView_Report
1. 역할: 비교 리포트. 측정값과 보정 결과 표, 보정 결과 요약(전체/OK/NG·ERROR), 공정별 썸네일 이미지.
2. 부모 `UserControl`, 1088×609, `BackColor=crWorkViewerBgColor`. 상수 `Height_Info_Area = 100`.
3. 컨트롤

| 이름 | 형식 | 텍스트 | 위치/크기 | 비고 |
|---|---|---|---|---|
| imagePanelOperation | ImagePanel | - | 디자이너 (0,0) 260×451 → Resize에서 Left=10, Top=10, Width=260(이미지 있음)/0(없음), Height=`ClientHeight-100` | BackColor crWorkViewerBgColor |
| dgvDetail | DataGridView | - | 디자이너 (266,0) 819×451 → Resize에서 Left=`image.Right+1`, Width=`ClientWidth - Left - 10`, Top/Height는 이미지 패널과 동일 | 3.1절 참조 |
| groupBox_Result | GroupBox | 보정결과 | 디자이너 (4,457) 1081×102 → Resize에서 Top=`dgv.Bottom+10`, Height=80, Left=10, Width=`ClientWidth-20` | ForeColor 밝은색 |
| labelTotalFeature | Label | `전체 형상 : ` | (6,33) | 굴림 20.25 Regular |
| labelTotalFeatureValue | Label | N | (153,33) | 굴림 20.25 Bold, ForeColor (224,224,224) |
| labelCorrectedOK | Label | `보정 OK : ` | (217,33) | 굴림 20.25 Regular |
| labelCorrectedOKValue | Label | N | (348,33) | Bold, ForeColor (0,192,0) |
| labelCorrectedNG | Label | `보정 NG/ERROR : ` | (425,33) | Regular |
| labelCorrectedNGValue | Label | N | (665,33) | Bold, ForeColor Red |
| comboBoxNG | ComboBox | - | (794,35) 106×20 | 폰트 12, DropDownList, Height=30, BackColor crWorkViewerBgColor, ForeColor 밝은색 |
| btnRetryMatching | RoundButton | 재보정 | (937,26) 123×36 | BorderThickness 2, **Visible=false** |

   - `btnRetryMatching.Left`는 Resize에서 `groupBox_Result.Right - 버튼폭 - 20`으로 계산되지만, 버튼은 그룹박스의 자식이라 부모 좌표계 값(`Right`)과 섞여 있다. 또한 버튼은 어디서도 표시되지 않는다.
4. 핸들러
   - `onReportMenuChanged(sender, ReportMemuChangedEventArgs e)`(public): `LastUpdateOperationName=e.Operation`, `LastUpdateFeatureID=e.FeatureID`, `LastUpdateFeature=e.Feature`로 저장한 뒤 `UpdateUI()`.
   - `WorkView_Report_VisibleChanged`: `Visible && !PrevVisibleStatus`일 때만 `UpdateUI()`. 이후 `PrevVisibleStatus=Visible`.
   - `UpdateUI()`(public)
     - `LastUpdateOperationName`이 비어 있으면 반환.
     - dgv 행과 NG 콤보를 비운다.
     - 공정이 `"전체"`이면 `LastUpdateFeature==null && LastUpdateFeatureID=="전체"`일 때만 모든 공정, 모든 형상에 대해 `addCMMDataFeature`를 호출한다.
     - 특정 공정이면 `LastUpdateFeatureID=="전체"`일 때 그 공정의 모든 형상에 대해, 아니면 `LastUpdateFeature!=null`일 때 그 형상에 대해 호출한다.
     - 위 모든 경우에 `feature.CorrectedResultList.Count>0 && feature.RefCMMDataFeatureList.Count>0` 조건이 붙는다.
     - 이후 `resetComboBoxNGItem()`: 콤보를 비우고 `clsNCData.IsComputedbyOnlyFeature`면 그대로 둔다. 아니면 `clsNCData.NGcomputedGroupList`의 항목을 중복 없이(`FindString<0`) 추가한다.
     - 요약 라벨: `labelTotalFeatureValue = TotalcomputedCount`, `labelCorrectedOKValue = Total - NGcomputedCount - ErrorcomputedCount`, `labelCorrectedNGValue = NGcomputedCount + "/" + ErrorcomputedCount`. 이 값은 필터와 무관한 전역 카운트다.
     - `dgvDetail.ClearSelection(); CurrentCell=null;` 후 `updateOperationImage(LastUpdateOperationName)`.
   - `addCMMDataFeature(group, groupID, feature, ref nErrorCoordNC)`: 형상의 `CorrectedResultList` 한 건마다 dgv 행 1개를 추가한다. 값 구성과 색은 3.1절에 있다. `nErrorCoordNC`는 코드 내에서 읽거나 증가하지 않는다.
   - `getOKResultText(upper, lower, dev)`: 3.1절 참조.
   - `updateOperationImage(op)`: `imagePanelOperation.ClearImages()` 후 다음을 수행한다.
     - op가 비었거나 `"전체"`이면 `clsNCData.openedImageFolderPathName`의 **하위 폴더**마다 `addImageItem(폴더경로, 폴더명)`을 호출한다.
     - 특정 공정이면 `dicOperationGroup[op].GroupCuttingNo.Replace("T","")`를 `cuttingNo`로 하고 `Path.Combine(루트, cuttingNo)`에서 `addImageItem`을 호출한다.
     - 마지막에 `WorkView_Report_Resize(null,null)`.
   - `addImageItem(path, cuttingNo)`: 폴더가 있으면 `Directory.GetFiles(path)`의 **모든 파일**(확장자 필터 없음)에 대해 `imagePanelOperation.AddImage(filePath, "T"+cuttingNo)`.
   - `comboBoxNG_SelectedIndexChanged`: 텍스트가 비어 있지 않으면 `sendChangedGroupViewReport(comboBoxNG.Text)` → `onChangedGroupViewReport?.Invoke(text)`.
   - `btnRetryMatching_Click` → `UpdateUI()`(버튼이 숨겨져 있어 도달하지 않음).
   - `WorkView_Report_Load`: 빈 핸들러.
5. public 멤버: 이벤트 `onChangedGroupViewReport`(Action\<string\>), 메서드 `sendChangedGroupViewReport(string)`, `UpdateUI()`, `onReportMenuChanged(...)`, 상수 `Height_Info_Area`.
6. 연결: FrmMain이 `workMenuReport`의 이벤트를 중계해 `onReportMenuChanged`로 전달한다. `onChangedGroupViewReport`는 FrmMain을 거쳐 `WorkMenu_Report.WorkView_Report_onChangedGroupViewReport`로 이어진다. NG 콤보 선택 → 메뉴의 공정 콤보 변경 → `onReportMenuChangedEvent` → `UpdateUI()`(이 과정에서 NG 콤보가 다시 비워짐).

### 2.15 WorkView_NC
1. 역할: 원본 NC와 변경 NC를 좌우로 비교 표시하고 변경된 축 값을 강조한다.
2. 부모 `UserControl`, 666×491, `BackColor=crWorkViewerBgColor`.
3. 컨트롤: `ncDiffBoxData`(NCDiffBox) Dock Fill. 내부 필드 `CurrentOperation="전체"`, `CurrentFilterIndex=0`.
4. 핸들러
   - `onNCMenuChanged(sender, NCMemuChangedEventArgs e)`(public): `CurrentOperation=e.Operation`. `FilterIndex<0`이면 0, 아니면 `e.FilterIndex`를 저장한다. `updateUI()` 후 공정이 `"전체"`가 아니면 `ncDiffBoxData.ScrollLineToTop(CurrentOperation)`을 호출한다. 공정 필터는 내용을 거르지 않고 해당 공정명이 나오는 줄로 스크롤만 한다.
   - `updateUI()`
     - 필터 0: `ncDiffBoxData.LoadContents(NCUpdater.OrgCoordinateNCLines, NCUpdater.ModifiedCoordinateNCLines)`. `NCUpdater.ModifiedCoordinateNCLineIndex`의 각 줄 번호 `n`에 대해 `HighlightDiffLine(NCUpdater.IsFanuc, n, OrgCoordinateNCLines[n], ModifiedCoordinateNCLines[n], Color.DarkOrange)`.
     - 필터 0 외: 같은 방식으로 `OrgFeatureNCLines`, `ModifiedFeatureNCLines`, `ModifiedFeatureNCLineIndex`를 사용한다.
   - `WorkView_NC_VisibleChanged`: Visible이면 `updateUI()`.
   - `WorkView_NC_Resize`: 빈 핸들러. private `highlightLine(RichTextBox, int, Color)`는 정의만 있고 호출되지 않는다.
5. public 멤버: `onNCMenuChanged(...)`.
6. 연결: FrmMain이 WorkMenu_NC의 이벤트를 중계한다. NCUpdater의 정적 목록을 읽는다.

### 2.16 WorkView_Send
1. 역할: 장비 전송 화면. 장비 배치 애니메이션, 전송 상태 로그, 서버 전송 실행.
2. 부모 `UserControl`, 736×466, `BackColor=crWorkViewerBgColor`.
3. 컨트롤

| 이름 | 형식 | 위치/크기 | 속성 |
|---|---|---|---|
| machine | MachineControl | Dock Fill (디자이너 (0,0) 736×318) | 5.6절 참조 |
| richTextBoxStatus | RichTextBox | Dock Bottom, 736×148 | 폰트 굴림 9.75. 배경은 기본값(밝은 배경 + 검정 글자 기본). 색 지정은 아래 |

4. 핸들러
   - 생성자: `machine.SetMachineName(getOperationName())`. `getOperationName()`은 `clsNCData.LineName + "-" + clsNCData.UnitNumber`이고, 생성 시점에는 둘 다 빈 값으로 보인다(추정).
   - `WorkView_Send_VisibleChanged`: Visible이면 `machine.SetMachineName("0" + getOperationName())`.
   - `onSend(sender,e)`(public async void) → `send()`
     - `IniControl.dicSectionConfig`에 `"ResultFile"` 섹션과 `"Address"` 키가 있으면 `uploadResult(주소)`를 호출한다. 결과 문자열에 `"success"`가 포함되면 `OutputLog.Write("전송 성공")`, 아니면 `OutputLog.Write($"전송 실패 : {text}")`를 쓴다.
     - 설정이 없으면 `OutputLog.Write("전송 실패 : Config 파일에 결과를 전송할 URL이 설정되어 있지 않습니다.")`.
   - `uploadResult(serverUrl)`(요약만)
     - `clsNCData.TotalcomputedCount`, `NGcomputedCount`, `ErrorcomputedCount`, `MeasuredTime`, `openedCoordinateFilePathName`, `openedFeatureFilePathName`와 `NCUpdater.LastSaveCoordinateFilePathName`, `LastSaveFeatureFilePathName`, `SavedCMMFilePathName`을 사용한다.
     - 파일 존재와 크기(100 MB = 104857600) 검증에서 실패하면 상태창에 OrangeRed로 메시지를 쓰고 그 문자열을 반환한다.
     - 통과하면 multipart POST를 한다. 필드명은 `equip_cd`, `all_cnt`, `ok_cnt`, `ng_cnt`, `measure_date`이고 파일은 `measure_file`, `before_file_1`, `after_file_1`, `before_file_2`, `after_file_2`다.
     - 흐름은 `machine.Run()` → `"* 전송을 시작합니다."` → `DelayAsync()`(1000 ms) → `"* 전송중..."` → `HttpClient.PostAsync` → 성공이면 `"* 전송이 완료되었습니다."`, 실패면 `전송 실패 : 서버오류 - {응답본문}`(Red) → `machine.Run(false)` → 응답 본문을 반환한다.
   - `addTextToStatus(text, color)`: 텍스트와 줄바꿈을 추가한 뒤 그 구간만 `SelectionColor=color`로 하고, 선택색을 Black으로 되돌리고 `ScrollToCaret()`.
   - `DelayAsync(int ms=1000)`(public): `Task.Delay(ms)`.
5. public 멤버: `onSend(object, EventArgs)`, `DelayAsync(int)`.
6. 연결: FrmMain이 WorkMenu_Send의 이벤트를 `onSend`로 중계한다. `MachineControl`을 포함한다.

### 2.17 NCDiffBox
5장 참조. 호스트는 WorkView_NC다. 부모 `UserControl`, `Dock=Fill`. 코드로 `SplitContainer`와 RichTextBox 2개를 구성하며 디자이너 컨트롤은 없다.

### 2.18 MachineControl
5장 참조. 호스트는 WorkView_Send다. 부모 `UserControl`.

### 2.19 Control.ImagePanel
5장 참조. 호스트는 WorkView_Report다. 네임스페이스 `HDIA.Control`, 부모 `UserControl`, 412×560.

### 2.20 RoundButton, MenuRadioButton, ColorSplitContainer
5장 참조.

### 2.21 ThemeColors
정적 클래스. 색 상수는 3.5절 표 참조. 사용처는 거의 모든 UserControl과 폼의 생성자다.

### 2.22 GlobalEvents
1. 역할: 모드 전환을 위한 전역 이벤트 버스.
2. 정적 클래스.
3. 컨트롤 없음.
4. 동작: `RaiseModeChanged(object sender, eMode mode)`는 `OnModeChanged`가 null이 아니면 호출한다. sender는 구독자(FrmMain)가 사용하지 않는다.
5. public 멤버: `event Action<object,eMode> OnModeChanged`, `static void RaiseModeChanged(object, eMode)`.
6. 구독: FrmMain.OnGlobalModeChanged. 발행: WorkView_Title, WorkMenu_Main, WorkMenu_NC. 구독 해제 코드는 없다.

### 2.23 ComboBoxItem
1. 역할: ComboBox에 표시 문자열과 객체를 함께 담는 래퍼.
2. 일반 클래스.
4. `ToString()`은 `Text`를 반환한다.
5. public 속성: `string Text`, `object Tag`.
6. 사용처: WorkMenu_Report.comboBoxFeature만 쓴다(Text=형상 ID 또는 `전체`, Tag=`clsNCData.Feature` 또는 null).

### 2.24 Properties.Resources / Properties.Settings
- `Resources`(internal, 자동 생성): `ResourceManager`(기본명 `HDIA.Properties.Resources`)와 `Culture`만 있다. 리소스 속성은 없다. 아이콘은 각 폼의 `ComponentResourceManager`(`$this.Icon`)로 읽는다.
- `Settings`(internal sealed, `ApplicationSettingsBase`): `Default`만 있고 설정 속성은 정의되지 않았다.

### 2.25 Program
1.1절 참조. 전역 예외 처리나 단일 인스턴스 처리는 없다.

### 2.26 OutputLog
1. 역할: 메시지를 출력창 또는 파일로 기록하는 정적 로거.
4. 동작
   - `Write(msg)`: `OnLog?.Invoke(msg)`. 구독자가 없으면 버려진다(`AttachTextBox` 전의 메시지는 유실).
   - `AttachTextBox(TextBox)`: `OnLog`에 람다를 구독한다. 줄은 `"[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + msg + Environment.NewLine`이다. `InvokeRequired`면 `Invoke`로 UI 스레드에서 `AppendText`를 실행한다.
   - `WriteToFile(msg, fileName, bUseDate=false)`: `clsCommon.GetLogDataPath()\{fileName}[_yyyyMMdd].log`를 **덮어쓰기**(`File.WriteAllText`, `msg + NewLine`)한다.
   - `AppendLogToFile(msg, fileName, bUseDate=false)`: 같은 경로에 `"[HH:mm:ss] " + msg + NewLine`을 **추가**한다.
5. public 멤버: `event Action<string> OnLog`, `Write`, `WriteToFile`, `AppendLogToFile`, `AttachTextBox`.
6. 호출: `OutputLog.Write`는 FrmOpen, NCUpdater, WorkView_Send, clsCMMData, clsNCData가 호출한다. `WriteToFile`은 clsNCData(`"MatchingResult"`), `AppendLogToFile`은 clsLicense가 사용한다.

### 2.27 eMode / eViewMode / Axis
- 정의는 1.4절과 아래에 있다. `Axis`: `None, eX, eY, eZ, eMinusX, eMinusY, eMinusZ`.
- `Axis` 사용처: `WorkMenu_Main.GetGroupAxis`(문자열 → Axis), `WorkView_Report.addCMMDataFeature`(Axis → 문자열 표시), `clsCommon.convertAxisToString`.

---

## 3. 표, 리스트, 트리 칸 구성과 색 규칙

### 3.1 WorkView_Report.dgvDetail (13열)

**공통 설정**
- 사용자 추가, 삭제, 행 크기 조절은 막았다.
- 행 머리는 숨겼다.
- FullRowSelect, MultiSelect=false, ReadOnly.
- GridColor DarkGray, CellBorderStyle Single, BorderStyle FixedSingle.
- `EnableHeadersVisualStyles=false`.
- 셀: BackColor crWorkMenuBgColor(31,31,31), ForeColor crTextBrightButton(235,235,235).
- 표 배경 crBackgroundGrid(55,55,55).
- 헤더: 높이 40(DisableResizing), BackColor crWorkViewerBgColor(17,17,17), ForeColor (235,235,235), 가운데 정렬.
- 행 높이 22, `AutoSizeRowsMode=None`.
- 선택색은 기본값이다.
- 셀 정렬은 지정하지 않았다(기본).

| 인덱스 | 열 이름 | 너비 | 값 출처 |
|---|---|---|---|
| 0 | 공정번호 | 100 | `$"{groupID}({arg})"`. arg는 `AngleA`가 비어 있지 않으면 `A{AngleA}`, 아니면 `B{AngleB}` |
| 1 | 형상 | 100 | `correctedResult.CMMFeatureID` |
| 2 | 항목 | 100 | `CMMParameterName + "(" + arg2 + ")" + arg3`. arg2는 CMM축(X/Y/Z)에 대응하는 그룹 매핑 `AixsTranslationCMM{X,Y,Z}ToNC`를 `X,-X,Y,-Y,Z,-Z`로 변환한 값, arg3은 `IsTranslationInvertSign{X,Y,Z}`가 true면 `(<->)`. X/Y/Z 외의 파라미터명이면 arg2가 빈 값이다. |
| 3 | 측정값 | 100 | `CMMMeasuredValue.ToString("F3")` |
| 4 | 기준값 | 100 | `CMMNominalValue` F3 |
| 5 | 상한공차 | 100 | `CMMUpperToleranceLimit` F3 |
| 6 | 하한공차 | 100 | `CMMLowerToleranceLimit` F3 |
| 7 | 편차 | 100 | `CMMDeviation` F3 |
| 8 | 판정 | 100 | `CMMResult`(원본 값 그대로) |
| 9 | 보정값 | **120** | 아래 조합 규칙 |
| 10 | 측정보정 | 100 | `CorrectedValue` F3 |
| 11 | 편차보정 | 100 | `CorrectedDivation` F3 |
| 12 | 판정보정 | 100 | `CorrectedResultOK ? "OK" : CorrectedResult.ToString("F3")`. 이후 아래 규칙으로 덮어쓸 수 있다. |

**보정값(9) 조합**
- 기본은 `TranslationValueAngle`이 유효(`clsCommon.IsValidValue`)하면 `Math.Round(값,3)`의 F3, 아니면 `"0.000"`.
- `TranslationValue1st`가 유효하고 0이 아니면 `"/" + 1st(F3)`를 붙인다.
- 1st가 위 조건이 아닌데 `flag`(2nd가 유효하고 0이 아님)면 `"/0.000"`을 붙인다.
- `flag`면 `"/" + 2nd(F3)`를 붙인다.
- 결과 형태는 `a`, `a/b`, `a/0.000/c`, `a/b/c`다.

**행 색, 판정보정(12) 규칙**(위에서부터 평가하며 해당하면 `continue`)

| 조건 | 판정보정(12) 값 | 행 BackColor | Tag |
|---|---|---|---|
| `!flag && IsErrorMeasurementAngle` | `ERROR_ANGLE` | crdgvERRORLine (220,53,69) | 설정 안 함 |
| `!flag && IsErrorMeasurementCoordinate` | `ERROR_COORD` | crdgvERRORLine | 설정 안 함 |
| `flag && IsErrorMeasurementFeature` | `ERROR_FEATURE` | crdgvERRORLine | 설정 안 함 |
| `!CorrectedResultOK` | `CorrectedResult.ToString("F3")` | crdgvNGLine (180,180,0) | `ResultCorrectedTagInfo` |
| `CorrectedResultOK` | `getOKResultText(...)` | 기본(31,31,31) | `ResultCorrectedTagInfo` |

- `flag`는 `TranslationValue2nd`가 유효하고 0이 아닌 경우다.
- `ResultCorrectedTagInfo`는 `resultItem`, `group`, `groupID`, `feature`를 가진다.
- 행 ForeColor는 바꾸지 않는다. 즉 모든 행의 글자색은 (235,235,235)다.
- OK 행은 기본 배경색을 그대로 쓰고, "보정 적용"을 구분하는 별도 색 규칙은 이 화면 코드에 없다. 보정 적용 여부는 열 9의 `/` 구분 값과 `ERROR_*`, 판정보정 문자열로만 구분된다.

**`getOKResultText(upper, lower, dev)` 막대 표기**
- `dev==0` → `"0.000"`
- `dev<0` → `n = min(ceil(|dev| / |lower| × 4), 4)`, 문자열은 `'-'×n + "|"`
- `dev>0` → `n = min(ceil(dev / upper × 4), 4)`, 문자열은 `"|" + '+'×n`

### 3.2 WorkView_MainCMMData

**ListView `listViewFeature`**

| 열 | 너비 | 정렬 | 값 |
|---|---|---|---|
| (헤더 숨김, 이름 `""`) | `ClientSize.Width-20`(Resize 시 갱신) | 가운데 | `Feature.ID + Feature.Description`, Tag=`clsCMMData.Feature` |

**DataGridView `dgvDetail`**
- 설정은 3.1절과 거의 같다. 다른 점은 CellBorderStyle Single, 헤더 높이 40, 행 템플릿 높이 23이다.
- 열 너비는 지정하지 않았다(DataGridView 기본값).
- 열은 7개이고 모두 `Measurements[i]`에서 온다.

| 열 이름 | 값 출처(`clsCMMData.Measurement` 속성) |
|---|---|
| 항목 | `ParameterName` |
| 측정값 | `MeasuredValue` |
| 기준값 | `NominalValue` |
| 상한공차 | `UpperToleranceLimit` |
| 하한공차 | `LowerToleranceLimit` |
| 편차 | `Deviation` |
| 판정 | `Result` |

- 숫자는 포맷 없이 넣는다(float 기본 표시). 행 색 규칙은 없다.

### 3.3 FrmAxisSetting 목록
- `cmbConfigNCFiles`: `Config.ini [Option] NCFiles`를 `,`로 분리한 문자열.
- `lsbGroupName`: `dicSectionConfig[선택 라인]`의 키(그룹명). 선택하면 값 `X,Y,Z,bool,bool,bool`을 콤보 3개와 체크박스 3개에 풀어 넣는다.

### 3.4 체크 리스트, 트리

**WorkMenu_Main.checkedListBoxOperation**
- 항목 문자열은 `CombineOPNameHoleChart(OpName, MachiningType, AngleA 또는 AngleB, GroupCuttingNo)`다. 이 함수는 `{opName}_{machiningType}`로 시작하고, 홀차트 매칭 시 `_{HoleName}`, 최우선 툴이면 `*`를 덧붙인다.
- 체크 상태는 `OperationItem.CalcInAngle`이고, 변경하면 같은 필드에 되쓴다.

**WorkMenu_Report.checkedListBoxOperation**
- 공정 항목: `CombineOPNameHoleChart(OpName, MachiningType, 각도그룹키, GroupCuttingNo)`, 체크=`OperationItem.CalcInOperation`.
- 형상 항목(FeatureMatching 활성 시에만): `"   " + feature.ID + 접미사`, 체크=`feature.IsFeatureCorrection`. 접미사는 `CorrectedResultList` 집계로 정한다.
  - 집계 변수: `a`(IsErrorMeasurementAngle 있음), `c`(IsErrorMeasurementCoordinate 있음), `f`(IsErrorMeasurementFeature 있음), `ng`(`!CorrectedResultOK` 있음), `second`(`TranslationValue2nd` 유효하고 ≠0 인 것이 있음).

| 조건(위에서부터) | 접미사 |
|---|---|
| `!second && a` | `_EA` |
| `!second && c` | `_EC` |
| `!second && f` | `_EF` |
| `ng` | `_NG` |
| 그 외 | 없음 |

- 이 접미사는 3.1절의 `ERROR_*`와 조건이 같지 않다. 3.1절은 행(결과 1건) 단위이고 `ERROR_FEATURE`는 2nd 값이 **있을 때** 표시한다. 이 메뉴의 `_EF`는 형상 내 2nd가 **없을 때** 붙는다.

**WorkMenu_Report.comboBoxFeature**: `ComboBoxItem`, `전체`(Tag null) + 선택 공정의 `Features`(Text=ID).

**FrmSaveReport.treeViewReport**
- 루트: 키=공정 그룹명, Checked=`group.IsSave`, 표시 조건 `group.CmmErrorThresholdList.Count>0 || 자식>0`.
- 자식: `feature.ID`, Checked=`feature.IsSave`, 표시 조건 `feature.CmmErrorThresholdList.Count>0`.
- 색 지정은 없다(기본).

### 3.5 ThemeColors 상수

| 상수명 | RGB | 주요 사용처 |
|---|---|---|
| crBackgroundMainForm | (38,38,38) | FrmMain 배경, 출력창 배경, 메뉴 라디오 기본 배경과 테두리 |
| crHighlightBgBlueButton | (58,146,233) | MenuRadioButton 마우스 오버 배경 |
| crCheckedNormalColor | (0,51,102) | MenuRadioButton 체크됨 배경 |
| crTextBrightButton | (235,235,235) | 공통 글자색(버튼, 콤보, dgv, RichTextBox, 출력창) |
| crBgSplitterLine | (80,80,80) | ColorSplitContainer 기본 SplitterColor |
| crWorkMenuBgColor | (31,31,31) | 4개 WorkMenu 배경, FrmAxisSetting 배경, dgv 셀 기본 배경 |
| crWorkViewerBgColor | (17,17,17) | WorkView 배경, NC 텍스트 배경, dgv 헤더 배경, ImagePanel, NCDiffBox |
| crWorkViewerTitleBgColor | (44,44,44) | WorkView_Title 배경 |
| crWorkViewerTitleTextColor | (144,144,144) | WorkView_Title 글자색 |
| crBgButton | (58,146,233) | RoundButton 배경과 테두리(Flat) |
| crBackgroundGrid | (55,55,55) | dgv 표 배경 |
| crdgvNGLine | (180,180,0) | 보정 NG 행 배경 |
| crdgvERRORLine | (220,53,69) | ERROR_* 행 배경 |

**상수 이외의 색**

| 위치 | 값 |
|---|---|
| NC 차이 강조 | `Color.DarkOrange` (WorkView_NC) |
| 보정 OK 숫자 | (0,192,0) |
| 보정 NG/ERROR 숫자 | Red |
| 전체 형상 숫자 | (224,224,224) |
| 전송 상태창 글자 | Black(기본/정상), OrangeRed(검증 실패), Red(서버 오류) |
| RoundButton 기본 테두리 | DarkGray |
| dgv GridColor | DarkGray |
| MachineControl | Gray(연결선), SteelBlue(PC 배경), LightGray(장비 배경, 이름 글자), Lime(발광) |
| groupBox 글자(FrmAxisSetting) | `SystemColors.ControlLightLight` |

---

## 4. 사용자 메시지

### 4.1 MessageBox (문구는 코드 그대로)

| 위치 | 문구 | 조건 |
|---|---|---|
| FrmMain.WorkView_Title_onSendDevice | `send device : 개발 진행 중` | eSend 모드에서 Title의 다음 버튼 클릭 |
| FrmOpen.btnOK_Click | `측정 데이터 파일의 경로가 없거나 파일을 열 수 없습니다.` | CMM 경로 비어 있거나 `File.Exists` false |
| FrmOpen.btnOK_Click | `좌표 보정에 필요한 파일의 경로가 없거나 파일을 열 수 없습니다.` | 좌표 경로 같은 조건 |
| FrmOpen.btnOK_Click | `개별 보정에 필요한 파일의 경로가 없거나 파일을 열 수 없습니다.` | 개별 경로 같은 조건 |
| FrmAxisSetting.btnApply_Click | `공정(라인번호)이 선택되지 않았습니다.` | 라인 콤보 미선택 |
| FrmAxisSetting.SaveSelectedValue | `중복된 축이 있습니다.  X, Y, Z를 다시 확인 바랍니다.` | `HasDuplicateIgnoringSign(x,y,z)` true (공백 2칸) |
| WorkMenu_Main.btnMatching_Click | `보정할 데이터가 선택되지 않았습니다.` | `dicOperationGroup.Count==0` 또는 `dicFeatures.Count==0` |
| WorkMenu_Main.GetGroupAxis | `Config.ini 파일에 {lineNumber}의 축 설정이 없습니다. 오동작 가능성이 있습니다. ` | 라인 섹션 없음 |
| WorkMenu_Main.GetGroupAxis | `Config.ini 파일에 {lineNumber}의 {p_groupName}축 설정이 없습니다. 그룹의 축을 확인해주세요.` | 그룹 키 없음 |
| WorkMenu_Main.GetGroupAxis | `축 설정이 올바르지 않습니다. {p_groupName} 그룹의 축을 확인해주세요.` | 값을 split한 개수 6 미만 |
| WorkMenu_Main.GetGroupAxis | `NC 축을 설정하지 않았습니다.  X, Y, Z를 모두 설정하시기 바랍니다.` | 앞 3개 요소 중 `""` |
| WorkMenu_Main.GetGroupAxis | `중복된 축이 있습니다.  X, Y, Z를 다시 확인 바랍니다.` | 부호를 무시한 중복 |
| WorkMenu_Send.btnSend_Click | `계산된 항목이 없어 전송할 수 없습니다.` | `clsNCData.ComputeStepCount==0` |
| WorkMenu_Send.btnSend_Click | `보정값이 적용된 NC 파일을 저장하지 않아 전송할 수 없습니다.` | `!clsNCData.IsSaveTranslationFile` |

### 4.2 출력창 로그 (OutputLog.Write, 앞에 타임스탬프 붙음)

| 위치 | 문구 | 조건 |
|---|---|---|
| FrmOpen.btnOK_Click | `썸네일 이미지 폴더 설정이 되어 있지 않아 이미지를 표시하지 않습니다.` | 이미지 경로가 비었거나 `File.Exists` false. 폴더 경로에는 `File.Exists`가 항상 false라 입력값이 유효한 폴더여도 출력된다. |
| WorkView_Send.send | `전송 성공` | 서버 응답 문자열에 `success` 포함 |
| WorkView_Send.send | `전송 실패 : {응답 또는 검증 실패 문자열}` | 위가 아닐 때 |
| WorkView_Send.send | `전송 실패 : Config 파일에 결과를 전송할 URL이 설정되어 있지 않습니다.` | `ResultFile/Address` 설정 없음 |

다음은 UI 외 클래스(읽기 대상이 아니지만 출력창에 나오는 문구)다. grep으로 호출 위치를 확인했다.
- NCUpdater: `{path} 파일을 찾을 수 없습니다.`, `각도 적용 실패 : 각도 보정값을 적용할 파일이 로드되어 있지 않습니다.`, `{CoordinateNCFile}{…} 파일을 저장하였습니다.`, `{FeatureNCFile}{…}파일을 저장하였습니다.`, `저장할 파일을 찾을 수 없습니다.`
- clsCMMData: `파일이 존재하지 않습니다: {path}`, `측정 파일 가져오기가 실패하였습니다. {path}`, `{파일명} 파일이 모두 로드되었습니다.`, `파일 읽기 중 오류 발생: {ex.Message}`
- clsNCData: `좌표 보정 파일이 존재하지 않습니다: …`, `개별 형상 보정 파일이 존재하지 않습니다: …`, `좌표 보정 파일 가져오기가 실패하였습니다. …`, `개별 형상 보정 파일 가져오기가 실패하였습니다. …`, `{path} 파일이 모두 로드되었습니다.`(좌표, 개별 각 1회), `{path} 파일을 찾을 수 없어 Hole Chart를 적용할 수 없습니다.`, `{text} Node를 찾을 수 없습니다.`, `===NC 코드의 데이터와 측정 데이터와 맵핑을 시작합니다.===`, `[{공정}] 공정의 [{형상}] 형상과 형상 이름이 일치하는 측정 데이터를 찾을 수 없습니다.`, `... 형상과 툴 번호({GroupCuttingNo})가 일치하는 측정 데이터를 찾을 수 없습니다.`, `... 형상과 직경이 일치하는 측정 데이터를 찾을 수 없습니다.`, `===NC 코드의 데이터와 측정 데이터와 맵핑을 종료합니다.===`

### 4.3 전송 상태창(WorkView_Send.richTextBoxStatus) 문구

| 색 | 문구 |
|---|---|
| OrangeRed | `좌표계 보정 파일(수정전)이 로드되지 않았거나 {경로} 경로에 존재하지 않습니다.` |
| OrangeRed | `좌표계 보정 파일(수정후)이 저장되지 않았거나 {경로} 경로에 존재하지 않습니다.` |
| OrangeRed | `개별 보정 파일(수정전)이 로드되지 않았거나 {경로} 경로에 존재하지 않습니다.` |
| OrangeRed | `개별 보정 파일(수정전)이 저장되지 않았거나 {경로} 경로에 존재하지 않습니다.` (수정후 파일 검증인데 문구가 `수정전`으로 되어 있음) |
| OrangeRed | `좌표계 보정 파일(수정전)의 크기({n})가 최대사이즈(104857600) 넘었습니다..` (마침표 2개) |
| OrangeRed | `좌표계 보정 파일(수정후)의 크기({n})가 최대사이즈(104857600) 넘었습니다.` |
| OrangeRed | `개별 항목 보정 파일(수정전)의 크기({n})가 최대사이즈(104857600) 넘었습니다.` |
| OrangeRed | `개별 항목 보정 파일(수정후)의 크기({n})가 최대사이즈(104857600) 넘었습니다.` |
| OrangeRed | `측정 파일의 크기({n})가 최대사이즈(104857600) 넘었습니다.` |
| Black | `* 전송을 시작합니다.` / `* 전송중...` / `* 전송이 완료되었습니다.` |
| Red | `전송 실패 : 서버오류 - {응답 본문}` |

### 4.4 고정 UI 문구
- 창 제목: `HDIA - 3D 보정 NC 시스템`
- 모드 캡션: `View : `, `오차 비교 `, `NC 데이터 오차 보정 비교 `, `장비 전송 시작 `
- 파일 대화상자 제목: `측정 데이터 파일 열기`, `좌표를 보정할 데이터 파일 열기`, `개별 형상을 보정할 데이터 파일 열기`
- 폴더 대화상자: `썸네일 폴더를 선택하세요`
- 각 컨트롤의 Text는 2장의 컨트롤 표를 참조한다.

---

## 5. 커스텀 컨트롤

### 5.1 RoundButton : Button
- **공개 API**
  - `Color BorderColor { get; set; }` = `Color.DarkGray`
  - `int BorderThickness { get; set; }` = 1
  - `int CornerRadius { get; set; }` = 15
- **상태 필드**: `isMouseOver`, `isMouseDown`. `OnMouseEnter/Leave/Down/Up`에서 각각 true/false로 바꾸고 `Invalidate()`한다. `MouseUp`은 커서가 밖에 있어도 `isMouseDown=false`로 한다.
- **OnPaint(pevent)**
  1. `Graphics.Clear(Parent?.BackColor ?? BackColor)`
  2. `SmoothingMode=AntiAlias`
  3. 채움색: `isMouseDown`이면 `ControlPaint.Dark(BackColor, 0.3f)`, `isMouseOver`이면 `ControlPaint.Light(BackColor, 0.3f)`, 아니면 `BackColor`
  4. 사각형 = `ClientRectangle`에서 `Width--`, `Height--`
  5. `GraphicsPath`: 사각형의 4모서리에 `AddArc(x, y, r, r, 시작각, 90)`을 이어 붙이고 `CloseFigure`한다. 시작각은 좌상 180, 우상 270, 우하 0, 좌하 90이며, 인자 `r`은 `CornerRadius`로 폭과 높이에 같은 값이 들어간다. 즉 `CornerRadius`는 반지름이 아니라 모서리 원의 지름이다.
  6. `FillPath(SolidBrush(채움색))` 후 `DrawPath(Pen(BorderColor, BorderThickness))`
  7. 텍스트: `TextRenderer.DrawText(g, Text, Font, 사각형, ForeColor, HorizontalCenter | VerticalCenter)`
- 사용 측에서는 생성자에서 `UseVisualStyleBackColor=false`, `FlatStyle=Flat`, `BackColor=crBgButton`, `FlatAppearance.BorderColor=crBgButton`, `ForeColor=crTextBrightButton`을 지정한다.
- Enabled=false 표현, 포커스 사각형은 없다. 애니메이션 타이머도 없다.

### 5.2 MenuRadioButton : RadioButton
- **생성자**
  - `Appearance=Button`, `AutoSize=false`, `TextAlign=MiddleCenter`, `FlatStyle=Flat`, `FlatAppearance.BorderSize=1`, `FlatAppearance.BorderColor=crBackgroundMainForm`, `ForeColor=crTextBrightButton`.
  - `BackColor = Checked ? crCheckedNormalColor : crBackgroundMainForm`
  - `MouseEnter`/`MouseLeave`/`CheckedChanged` 이벤트에 자신의 핸들러를 연결한다.
- **public 핸들러**
  - `MenuButton_MouseEnter`: `BackColor=crHighlightBgBlueButton`(체크 여부와 무관).
  - `MenuButton_MouseLeave`, `MenuButton_CheckedChanged`: `BackColor = Checked ? crCheckedNormalColor : crBackgroundMainForm`.
  - `OnHandleCreated`: 기반 호출 후 `UpdateBackColor()`(private, 같은 색 계산).
- OnPaint 재정의는 없다. 그리기는 FlatStyle.Flat 기본 렌더링이다. 애니메이션은 없다.
- FrmMain은 `CheckedChanged`에서 `MenuButton_CheckedChanged`를 한 번 더 호출한다(중복).

### 5.3 ColorSplitContainer : SplitContainer
- `Color SplitterColor { get; set; }` = `ThemeColors.crBgSplitterLine`
- `OnPaint(e)`: `base.OnPaint(e)` 후
  - `Orientation.Horizontal`이면 `FillRectangle(brush, 0, SplitterDistance, Width, SplitterWidth)`
  - 아니면 `FillRectangle(brush, SplitterDistance, 0, SplitterWidth, Height)`
- FrmMain이 두 컨테이너 모두 SplitterWidth를 2로 하고 `SplitterColor=(80,80,80)`로 둔다.

### 5.4 Control.ImagePanel : UserControl (네임스페이스 HDIA.Control)
- 크기 412×560. 내부에 `FlowLayoutPanel flowLayoutPanel`(디자이너 (0,0) 412×560)이 있다.
- **생성자 설정**: `AutoScroll=true`, `WrapContents=true`, `FlowDirection=LeftToRight`, `Dock=Fill`, `BackColor=crWorkViewerBgColor`, `ForeColor=crTextBrightButton`.
- **공개 API**
  - `int GetImageCount()`: `flowLayoutPanel.Controls.Count`
  - `void AddImage(string filePath, string Name)`
    - `m=10`, `w = flowLayoutPanel.Width - 20 - SystemInformation.VerticalScrollBarWidth`, `h = (int)(w*3.0/4.0)`, 캡션 높이 20
    - 항목 `Panel`: Width=w, Height=`h+20+10`, Margin=10
    - `PictureBox`: `Image=Image.FromFile(filePath)`, SizeMode Zoom, Left=10, Width=w, Height=h, Dock Top
    - `Label`: Text=`"<"+Name+">"`, TextAlign TopCenter, Dock Top, Height 20
    - 패널에 Label을 먼저, PictureBox를 나중에 추가한다. 도킹 순서상 이미지가 위에, 캡션이 그 아래에 놓일 것으로 추정한다.
  - `void ClearImages()`: 각 항목 패널의 PictureBox 이미지를 `Dispose()`한 뒤 `flowLayoutPanel.Controls.Clear()`(패널 컨트롤 자체는 Dispose하지 않는다).
- 타이머, OnPaint 재정의는 없다.

### 5.5 NCDiffBox : UserControl
- **구성**: `Dock=Fill`. 코드로 `SplitContainer split`(Vertical, Dock Fill, `SplitterDistance = base.Width/2`)을 만들고 Panel1에 `rtbOrgNC`, Panel2에 `rtbModifyNC`를 넣는다.
  - `SplitterDistance`의 `Width`는 생성 시점의 컨트롤 폭이다. 값은 알 수 없다(추정: 기본 UserControl 폭).
- **SyncRichTextBox : RichTextBox**: `WndProc`에서 `m.Msg == 276`(WM_HSCROLL)이면 `HScrollMessage` 이벤트(`Action<Message>`)를 발생시킨 후 base를 호출한다.
- **두 RichTextBox 설정**

| 항목 | rtbOrgNC | rtbModifyNC |
|---|---|---|
| Dock | Fill | Fill |
| Font | 굴림 10 | 굴림 10 |
| ReadOnly / WordWrap | true / false | true / false |
| ScrollBars | Horizontal | Both |
| BackColor / ForeColor | crWorkViewerBgColor / crTextBrightButton | 같음 |

- **스크롤 동기화**
  - 상수: `EM_GETSCROLLPOS=1245`, `EM_SETSCROLLPOS=1246`. P/Invoke `SendMessage`로 user32 호출. `_syncing` 재진입 가드를 쓴다.
  - 수직: `rtbModifyNC`의 `VScroll`, `MouseWheel`, `KeyUp`, `Resize` 이벤트에서 `SyncVScroll()`을 호출한다. 이 메서드는 `EM_GETSCROLLPOS`로 수정본의 `POINT`를 읽어 `EM_SETSCROLLPOS`로 원본에 적용한다. **한 방향(수정본 → 원본)**이다. 원본에는 수직 스크롤 바가 없고, 원본 측 휠 동작은 동기화하지 않는다.
  - 수평: 양쪽 `HScrollMessage`가 `SyncHScroll(m)`을 호출한다. 메시지를 발생시킨 창의 반대쪽 핸들에 같은 `Msg/WParam/LParam`을 `SendMessage`로 전달한다(양방향).
- **공개 API**
  - `LoadContents(string[] orgContents, string[] modifyContents)`: 두 박스를 Clear한 뒤 null이 아니면 각각 `string.Join(Environment.NewLine, ...)`으로 Text를 설정하고 `SyncVScroll()`을 호출한다.
  - `HighlightLine(int lineIndex, Color highlightColor)`: 범위 안이면 해당 줄 전체를 선택해 `SelectionBackColor`를 적용하고 선택을 해제한다. 프로젝트 내에서 호출하는 곳이 없다.
  - `HighlightDiffLine(bool bFanuc, int lineIndex, string orgLine, string modifyLine, Color highlightColor)`
    - `firstChar = rtbModifyNC.GetFirstCharIndexFromLine(lineIndex)`, 0 미만이면 반환.
    - `GetChangedAxisTokens(...)`의 각 토큰에 대해 `Select(firstChar + Start, Length)` 후 `SelectionBackColor`를 적용한다. 끝에서 `Select(TextLength, 0)`.
  - `bool ScrollLineToTop(string searchText)`: 빈 문자열이면 false. `rtbModifyNC.Find(searchText, None)`으로 찾아 그 줄의 첫 문자에 캐럿을 놓고 `ScrollToCaret()`. 찾으면 true.
  - 중첩 공개 형식: `SyncRichTextBox`, `struct AxisToken { char Axis; string Value; int Start; int Length; }`.
- **차이 토큰 계산 (`GetChangedAxisTokens`)**: 수정줄의 토큰마다 원본줄에서 같은 `Axis`의 **첫 번째** 토큰을 찾는다. 없거나 `Value` 문자열이 다르면 변경 토큰으로 추가한다.
  - **Fanuc(`ParseAxisTokens`)**
    - 줄을 문자 단위로 훑는다.
    - `X`, `Y`, `Z`를 만나면 뒤따르는 숫자, `.`, `-` 연속을 값으로 취한다(비어 있지 않을 때만).
    - 이어서 `addHash998Token`을 적용한다.
  - **Siemens(`ParseAxisTokensByComma`)**
    - 첫 `(`와 마지막 `)`가 있어야 한다. 없거나 순서가 잘못되면 `998=` 토큰만 반환한다.
    - 괄호 안을 `,`로 split한다. 기본 X,Y,Z 인덱스는 4,5,6이다.
    - 줄에 `Config.ini [Output] Siemens_FeatureCoordinateName` 값(없으면 기본 `P_G441`)이 포함되면 6,7,8을 쓴다.
    - 각 토큰은 `Trim`한 값이고 시작 위치는 공백을 반영해 계산한다.
    - 이어서 `addHash998Token`을 적용한다.
  - **`addHash998Token`**: 줄에서 `998=`을 찾아, 그 뒤부터 공백 또는 `(` 직전까지를 값으로 하는 `Axis='#'` 토큰을 추가한다.
- 애니메이션 타이머는 없다.

### 5.6 MachineControl : UserControl
- **상태**: `picSender`(PictureBox), `machines[10]`(PictureBox), `tokenMachineInfo[4]`, `_blinkOn`, `_isRunning`, `_glowColor=Lime`, `_blinkTimer`, `_activeMachineIndex=-1`. 생성자에서 `DoubleBuffered=true`를 켠다. `Resize` 시 `LayoutControls()`.
- **생성 시 컨트롤**
  - `picSender`: SizeMode Zoom, BackColor SteelBlue, BorderStyle FixedSingle.
  - `machines[i]`(i=0..9): SizeMode Zoom, BackColor LightGray, FixedSingle, `Tag = i+1`.
- **이미지 로드(`MachineControl_Load`)**
  - `Application.StartupPath\pc.png`가 있으면 `picSender.Image`로 로드한다.
  - `Application.StartupPath\mct.png`는 존재 확인 없이 10개 모두에 `Image.FromFile`로 로드한다. 이미지는 Dispose하지 않는다.
- **`LayoutControls()`** (폭 W, 높이 H가 모두 0보다 클 때)
  - `senderCol = W*20/100`
  - `senderSize = max(min(senderCol, H)*75/100, 30)`. 정사각형으로 `Left=(senderCol-senderSize)/2`, `Top=(H-senderSize)/2`.
  - 장비 영역: `areaH = H*70/100`, `topMargin = (H-areaH)/2`, `cols=5`, `rows=2`, `gapV=10`, `cellW = (W-senderCol)/5`, `cellH = (areaH-gapV)/2`, `size = max(min(cellW,cellH)*80/100, 30)`.
  - 장비 i: `col=i%5`, `row=i/5`, `Left = senderCol + col*cellW + (cellW-size)/2`, `Top = topMargin + row*(cellH+gapV) + (cellH-size)/2`, 정사각형.
  - 마지막에 `Invalidate()`.
- **`OnPaint`**
  1. `base.OnPaint`, AntiAlias.
  2. 회색 선(Gray, 폭 2): 주 선은 `(picSender.Right, 송신기 세로중심)` → `(machines[4] 가로중심, 같은 y)`다. 각 장비 i마다 `(해당 열 중심 x, 주 선 y)` → `(같은 x, 장비 중심 y)`로 수직선을 그린다. 열 중심은 `machines[col]`의 가로 중심이다.
  3. 활성 장비(`_activeMachineIndex`)에 `DrawGlowRect(g, machines[j].Bounds, _glowColor)`.
  4. `DrawName(g, picSender, "작업자PC")`(아래쪽 배치).
  5. 각 장비 이름: `$"{tokenMachineInfo[0]}{tokenMachineInfo[1]}-{k+1}"`. k<5(윗줄)이면 위에, 아니면 아래에 둔다.
- **`DrawGlowRect(g, rect, color)`**: i=1..6에 대해 `Pen(Color.FromArgb(40 - i*5, color), 폭 i*2)`, `LineJoin=Round`로 `DrawRectangle(rect.X-i, rect.Y-i, rect.Width+2i, rect.Height+2i)`. 알파는 35, 30, 25, 20, 15, 10이다.
- **`DrawName(g, target, text, bTop=false)`**: 간격 4, 높이 20. 위쪽이면 `Rectangle(target.Left, target.Top-20-4, target.Width, 20)`, 아래쪽이면 `Rectangle(target.Left, target.Bottom+4, target.Width, 20)`. 폰트는 `맑은 고딕 9 Bold`, 브러시 LightGray, 가운데 정렬(가로/세로).
- **공개 API**
  - `SetMachineName(string name)`: 비어 있지 않으면 `Regex.Replace(name, "(?<=\\d)(?=[A-Za-z])|(?<=[A-Za-z])(?=\\d)|-", " ")`로 숫자와 영문 경계, 하이픈을 공백으로 바꿔 분리하고, 앞 3개 토큰을 `tokenMachineInfo[0..2]`에 저장한다. 이전 활성 장비를 해제한 뒤 `int.Parse(tokenMachineInfo[2]) - 1`번 장비를 활성화한다(`activeMachine`, `Invalidate`). 예: `"040A-3"` → 토큰 `040`, `A`, `3` → 이름 표시는 `040A-1`..`040A-10`, 활성은 3번(인덱스 2). 생성자는 `"40A-1"`을 넘긴다.
  - `Run(bool bStart=true)`
    - true: `_blinkTimer`(`System.Windows.Forms.Timer`)를 최초 1회 생성하고 `Interval=400`, `Tick += BlinkTimer_Tick`. `_isRunning=true; Start()`.
    - false: `_isRunning=false; _glowColor=Lime; Stop(); Invalidate()`.
- **애니메이션**: `BlinkTimer_Tick`(400 ms 간격)에서 `_isRunning`이면 `_blinkOn`을 토글한다. `_glowColor`는 `_blinkOn ? Lime : Color.Transparent`이고 `Invalidate()`한다. `Color.Transparent`는 RGB (255,255,255)이므로 알파 값만 적용되어 꺼짐 상태에서는 완전히 투명이 아니라 옅은 흰색 테두리로 그려진다(.NET 동작 기준 추정). 정지 상태의 글로우는 Lime이다.
- 타이머와 이미지의 Dispose 처리는 없다.

---

## 6. 폼 간 데이터 전달 흐름

### 6.1 FrmOpen → FrmMain → 정적 데이터

| FrmOpen 속성 | 받는 곳 |
|---|---|
| `SelectedOperationName` (예: `40`) | `clsNCData.LineNumber` |
| `SelectedOperationName + SelectedColumn` (예: `40A`) | `clsNCData.LineName` |
| `SelectedMachineNo` | `clsNCData.UnitNumber` |
| `SelectedCMMDataFilePath` | `clsCMMData.LoadCMMData(path)` |
| `SelectedCoordinateFilePath`, `SelectedFeatureFilePath` | `clsNCData.LoadTranslationData(coord, feature)` |
| `SelectedImageFilePath` | `clsNCData.openedImageFolderPathName` |

- 반환 신호는 `DialogResult.OK`/`Cancel`뿐이다. FrmMain은 OK일 때만 위를 대입한다.
- `LoadTranslationData`는 내부에서 `clearAll()`을 호출해 `dicOperationGroup`, `dicAngleGroup`, `listOriginalGCodeLine`, `dicHoleChart`를 비우고 `ComputeStepCount=0`, `IsSaveTranslationFile=false`로 되돌린다(코드 확인).
- FrmOpen의 경로 기본값은 `Config.ini [DefaultFolderPath]`의 `{공정}_CMMFolder` / `_CoordinateFolder` / `_FeatureFolder` / `_ImageFolder` 키에서 온다.

### 6.2 FrmAxisSetting → Config.ini → WorkMenu_Main
- **쓰기**: `Application.StartupPath\Config.ini`의 섹션 `{라인번호}` (`NCFiles` 항목 중 하나, 예: `40`)에 키 `{그룹명}` = `"{X축},{Y축},{Z축},{X반전},{Y반전},{Z반전}"`. 축은 `X|-X|Y|-Y|Z|-Z`, 반전은 `True|False`다.
  - 예시 형식: `X,-Y,Z,False,True,False`.
  - 방식은 `IniControl.WritePrivateProfileString`(Win32 API)이고, 동시에 메모리 사전 `IniControl.dicSectionConfig[라인][그룹]`도 갱신한다.
- **읽기**: `WorkMenu_Main.GetGroupAxis`가 `dicSectionConfig[clsNCData.LineNumber][그룹명]`을 `,`로 분리해 6개 이상인지 확인하고 `Axis[3]`와 `bool[3]`로 변환한다. 변환 결과는 `clsOperationGroup.SetAxisOperation(...)`, `SetAxisOperationInvertSign(...)`로 전달된다.
- 목록의 출처: 라인 번호 목록은 `[Option] NCFiles`, 그룹 목록은 `dicSectionConfig[라인]`의 키다.

### 6.3 FrmSaveReport → NCUpdater
- `btnSave_Click`에서 노드 체크 상태를 `clsOperationGroup.IsSave`와 `Feature.IsSave`에 기록하고 `DialogResult=OK`로 닫는다. 두 필드의 기본값은 true(clsNCData 생성자에서 확인).
- `WorkMenu_NC`는 OK일 때 `NCUpdater.Update()`를 호출한다. NCUpdater가 `feature.IsSave`와 `value.IsSave`를 참조한다(`NCUpdater.cs` 317행과 485행에서 사용 확인).
- 창을 X로 닫으면 DialogResult가 Cancel이 되어 플래그는 쓰이지 않는다.

### 6.4 모드 간 전달(정적 상태)
- 매칭 진행도: `clsNCData.ComputeStepCount`는 0(초기) → 1(WorkMenu_Main 매칭 완료) → 2(공정매칭) → 3(개별형상매칭). WorkMenu_Send가 0인지 검사한다.
- 저장 여부: `clsNCData.IsSaveTranslationFile`은 `NCUpdater`가 저장 시 true로 설정한다(`NCUpdater.cs` 623행). WorkMenu_Send가 검사한다.
- 저장 경로: `NCUpdater.LastSaveCoordinateFilePathName`, `LastSaveFeatureFilePathName`, `SavedCMMFilePathName`을 WorkMenu_NC, WorkMenu_Send, WorkView_Send가 읽는다.
- NC 비교 뷰의 원본과 변경본: `NCUpdater.Org*/Modified*NCLines`, `Modified*NCLineIndex`, `IsFanuc`를 WorkView_NC가 읽는다.

---

## 7. 재구현 시 주의할 점 (사실 기반 관찰)

**미사용, 도달 불가 코드**
1. `FrmOpenNetwork`: 어디서도 생성되지 않는다. 빈 폼이고 속성은 `""`을 반환한다.
2. `WorkView_MainResult`와 `radioBtnMainMenuResult`: 모든 모드에서 서브 라디오가 `Visible=false`라 화면에 나올 수 없다. `eViewMode.eViewMainResult` 분기만 존재한다.
3. `Properties.Resources`에는 리소스 속성이 없고 `Properties.Settings`에는 설정이 없다. 이미지 `pc.png`, `mct.png`는 임베디드가 아니라 실행 폴더의 파일로 읽는다.
4. 빈 핸들러: `WorkMenu_Main.roundButtonApply_Click`, `WorkMenu_Main_Load`, `WorkView_Report_Load`, `WorkView_NC_Resize`, `FrmOpen.comboColumn_SelectedIndexChanged`.
5. 미사용 메서드: `NCDiffBox.HighlightLine`, `WorkView_NC.highlightLine`.
6. `WorkView_Report.btnRetryMatching`은 `Visible=false`로 초기화되고 코드에서 표시하지 않으므로 클릭 불가다. `addCMMDataFeature`의 `ref int nErrorCoordNC` 인자는 증가하거나 읽는 곳이 없다.
7. `FrmOpen.button1`(DEBUG테스트)은 숨김이다. 코드에 하드코딩된 파일명 로직이 있다.

**중복 초기화, 중복 호출**
8. `FrmMain` 배경색이 생성자와 `initControls`에서 두 번 설정된다.
9. `MenuRadioButton`이 자체 `CheckedChanged`에서 `MenuButton_CheckedChanged`를 호출하는데, FrmMain의 `radioBtnMenu_CheckedChanged`도 같은 메서드를 한 번 더 호출한다.
10. WorkMenu와 WorkView의 `BackColor`, `Dock=Fill`, `Padding=0`, `BorderStyle=None` 설정은 생성자와 FrmMain의 `Dock=Fill` 지정이 겹친다.
11. `WorkMenu_Report`는 Visible이 되는 순간 `updateOperationUI`가 이벤트를 발생시켜 `WorkView_Report.UpdateUI()`가 실행된다. 이어서 WorkView_Report가 Visible이 될 때 `UpdateUI()`가 한 번 더 실행된다(`updateWorkMenu`가 `updateWorkView`보다 먼저 호출됨). 같은 계산이 2회 이뤄진다.

**이상 동작 가능성**
12. **취소 처리 없음**: `WorkMenu_Main.btnOpen_Click`은 FrmOpen의 취소 여부를 알지 못한다. 취소해도 이전에 로드된 데이터가 있으면 `MappingNCDataWithCMMData()`와 `updateAngleGroupUI()`, 뷰 갱신이 다시 실행된다.
13. **이미지 경로 로그**: `FrmOpen.btnOK_Click`은 폴더 경로에 `File.Exists`를 쓰므로 유효한 폴더를 입력해도 `썸네일 이미지 폴더 설정이 되어 있지 않아…` 로그가 항상 출력된다.
14. `FrmOpen`의 세 콤보는 DropDownList가 아니라서 목록에 없는 값을 직접 입력할 수 있다. 이 값이 `clsNCData.LineNumber` 등으로 그대로 전달된다. 파일 선택 시 `Directory.SetCurrentDirectory`로 프로세스 작업 디렉터리가 바뀐다. `FrmOpen`의 `DefaultFolderPath` 값이 폴더면 `OK`의 `File.Exists` 검증에 걸리므로 사용자가 파일을 직접 선택해야 한다(추정: ini에는 파일 경로를 쓰는 규약).
15. `WorkMenu_Main.btnMatching_Click`은 루프 중간에 `GetGroupAxis`가 null을 반환하면 `return`한다. 앞선 그룹의 축 설정은 이미 적용된 상태로 남고 이후 그룹은 미적용이다. `LineNumber`가 비어 있는 경우 메시지가 전혀 나오지 않는다. 또한 `ComputeStepCount=1`은 `RaiseModeChanged(eReport)` 이후에 대입된다.
16. `WorkMenu_Main`과 `WorkMenu_Report`는 같은 `CombineOPNameHoleChart`를 호출하지만 각도 인자가 다르다(Main은 `AngleA` 또는 `AngleB`, Report는 각도 그룹 키).
17. **Title 버튼 문구**: `WorkView_Title.updateControl(eSend)`는 `btnNext.Text`를 바꾸지 않아 이전 모드의 문구(`장비 전송`, 상단 라디오로 바로 진입했다면 다른 문구)가 남는다. 이 상태에서 버튼을 누르면 `send device : 개발 진행 중` 메시지가 뜬다. `btnNext`는 어떤 모드에서도 숨겨지지 않는다.
18. 모드 전환 시 `GlobalEvents`를 거치는 경로와 상단 라디오를 직접 누르는 경로가 있다. 후자는 이벤트를 발생시키지 않으므로 `GlobalEvents.OnModeChanged` 구독자를 추가하더라도 직접 클릭은 감지하지 못한다.
19. `WorkMenu_Report.WorkMenu_Report_Resize`는 `groupBoxSelect.Height`를 항상 `btnOperationMatching.Top` 기준으로 계산한다. `btnFeatureMatching`이 표시되는 동안에는 `btnOperationMatching`의 위치가 갱신되지 않으므로 그 상태에서 창 크기를 바꾸면 이전 값이 기준이 된다.
20. `WorkView_Report.WorkView_Report_Resize`에서 `btnRetryMatching.Left`를 그룹박스의 부모 좌표(`groupBox_Result.Right`)로 계산한다. 버튼은 그룹박스의 자식이다.
21. **이미지 폭 계산**: `ImagePanel.AddImage`는 호출 시점의 `flowLayoutPanel.Width`로 이미지 폭을 정한다. `WorkView_Report_Resize`는 이미지가 0개면 패널 폭을 0으로 만든다. 이미지를 처음 추가하는 시점의 폭이 0이면 계산이 0에 기반할 가능성이 있다(추정). 폭 260은 이미지 추가 이후에 설정된다.
22. `updateOperationImage`는 폴더의 모든 파일을 `Image.FromFile`로 여는 구조라 이미지가 아닌 파일이 있으면 예외가 날 수 있다(추정). 로드한 이미지 파일은 `ClearImages`까지 잠긴다.
23. `ImagePanel.ClearImages`는 `Controls.Clear()`만 호출하고 항목 패널은 Dispose하지 않는다.
24. `WorkView_MainCMMData.UpdateViewerContents`는 목록만 갱신하고 dgv를 비우지 않아, 새 데이터를 열어도 형상을 선택하기 전까지 이전 표가 남는다. `WorkView_MainNCData.UpdateViewerContents`는 줄이 0개면 기존 내용을 지우지 않는다.
25. `NCDiffBox`의 수직 스크롤은 수정본에서 원본으로 한 방향이다. 원본 박스에는 수직 스크롤바가 없다. 차이 계산은 같은 축 문자의 첫 토큰끼리만 비교한다. 한 줄에 같은 축이 여러 번 나오면 두 번째 이후는 첫 토큰과 비교된다.
26. `WorkView_NC`의 공정 필터는 내용을 거르지 않고 `Find(공정명)`으로 첫 일치 위치로 스크롤하는 것이 전부다.
27. **FrmAxisSetting**: 성공 시 안내 메시지가 없다. 그룹을 선택하지 않고 `모두 적용`도 체크하지 않은 채 적용을 눌러도 아무 반응이 없다. 파일 쓰기가 즉시 발생하므로 닫기 전에도 취소할 수 없다. `Option/NCFiles`나 라인 섹션이 없으면 예외 가능성이 있다(키 접근에 `ContainsKey` 검사가 없다). `Dock=Fill`이 최상위 폼에 설정되어 있다.
28. **FrmSaveReport**: 취소 버튼이 없다. `FrmSaveReport`와 `FrmOpen`은 `using`이나 `Dispose` 없이 생성된다.
29. **WorkView_Send**
    - `onSend`가 `async void`이고 `PostAsync` 주변에 try/catch가 없다. 예외가 나면 `machine.Run(false)`가 실행되지 않아 깜빡임이 계속될 수 있다.
    - 개별 보정 파일(수정후) 검증 실패 문구가 `수정전`으로 되어 있다(복붙 오류 추정).
    - 마지막 `savedCMMFilePathName` 검증은 `File.Exists` 없이 `FileInfo.Length`를 읽는다. 파일이 없으면 `FileNotFoundException`이 발생한다(.NET 동작).
30. **MachineControl**: `mct.png`는 존재 확인 없이 `Image.FromFile`한다(`pc.png`만 확인). 이미지와 Timer를 Dispose하지 않는다. `SetMachineName`은 `tokenMachineInfo[2]`를 `int.Parse`하므로 형식이 맞지 않는 이름이 들어오면 예외가 난다(WorkView_Send는 이름을 `"0"+LineName+"-"+UnitNumber`로 만든다). 이름 토큰이 3개 미만이면 이전 토큰이 유지된다. `MachineColumnCenterX(colIndex, cols)`의 `cols`는 사용하지 않는다.
31. **출력창**: `ReadOnly`가 아니라 사용자가 직접 편집 가능하다. 저장은 `Encoding.UTF8`(BOM 포함)이다. `OutputLog.Write`는 `AttachTextBox` 호출 전에는 메시지를 버린다. `OutputLog.WriteToFile`은 덮어쓰기, `AppendLogToFile`만 이어쓰기다.
32. **FrmMain 레이아웃**: `splitContainerMain.Height`를 Resize 때마다 `ClientHeight - 58`로 덮어쓴다(Dock=Bottom). 디자이너의 높이 638과 SplitterDistance 471은 런타임에 의미가 달라진다. `MinimumSize`가 없어 창을 작게 줄이면 `ClientHeight-58`이 음수일 수 있다(추정).
33. **WorkMenu_Send**: 갱신이 `labelAddress.VisibleChanged`에 연결되어 있다. 컨트롤 교체 시 이 연결을 옮겨야 한다. `labelAddressValue`는 설정 파일의 전송 경로를 그대로 화면에 표시한다.
34. **WorkView_Title**: `CurrentMode`는 `updateControl` 호출로만 갱신된다. FrmMain의 `updateWorkView`가 모든 전환에서 호출하므로 일치하지만, 단독 사용하면 기본값 `eMain`이다.
35. **ComboBox 높이**: `Height=30` 대입과 폰트 12 설정이 함께 있어 실제 높이는 폰트로 결정될 수 있다(추정: WinForms ComboBox는 폰트로 높이를 결정).

---

## 부록. 대상 클래스와 명세 반영 위치

| 클래스 | 반영 위치 | 클래스 | 반영 위치 |
|---|---|---|---|
| FrmMain | 1장, 2.1 | WorkView_Report | 2.14, 3.1 |
| FrmOpen | 2.2, 6.1 | WorkView_NC | 2.15 |
| FrmOpenNetwork | 2.3, 7장 | WorkView_Send | 2.16, 4.3 |
| FrmAxisSetting | 2.4, 6.2 | NCDiffBox | 2.17, 5.5 |
| FrmSaveReport | 2.5, 6.3 | MachineControl | 2.18, 5.6 |
| WorkMenu_Main | 2.6 | Control.ImagePanel | 2.19, 5.4 |
| WorkMenu_Report | 2.7, 3.4 | RoundButton | 5.1 |
| WorkMenu_NC | 2.8 | MenuRadioButton | 5.2 |
| WorkMenu_Send | 2.9 | ColorSplitContainer | 5.3 |
| WorkView_Title | 2.10 | ThemeColors | 2.21, 3.5 |
| WorkView_MainCMMData | 2.11, 3.2 | GlobalEvents | 2.22, 1.5 |
| WorkView_MainNCData | 2.12 | ComboBoxItem | 2.23 |
| WorkView_MainResult | 2.13 | Properties.Resources / Settings | 2.24 |
| Program | 1.1, 2.25 | OutputLog | 2.26 |
| eMode / eViewMode / Axis | 1.4, 2.27 | | |
