# HDIA v21 메서드·멤버 색인 (디컴파일 결과에서 자동 추출)

시그니처만 추출한 색인이다. 본문은 포함하지 않는다. 디자이너 코드(InitializeComponent/Dispose)는 제외했다.

## ColorSplitContainer
- 속성: Color SplitterColor
- `protected override void OnPaint(PaintEventArgs e)`

## ComboBoxItem
- 속성: object Tag, string Text
- `public override string ToString()`

## Control.ImagePanel
- `public int GetImageCount()`
- `public void AddImage(string filePath, string Name)`
- `public void ClearImages()`

## FrmAxisSetting
- `private void FrmAxisSetting_Load(object sender, EventArgs e)`
- `private void InitControlItems()`
- `private void InitLineNumberCombobox()`
- `private void cbbConfigNCFiles_SelectedIndexChanged(object sender, EventArgs e)`
- `private void InitGroupNameListbox()`
- `private void btnClose_Click(object sender, EventArgs e)`
- `private void lsbGroupName_SelectedIndexChanged(object sender, EventArgs e)`
- `private void btnApply_Click(object sender, EventArgs e)`
- `private bool SaveSelectedValue()`

## FrmMain
- `private void FrmMain_Load(object sender, EventArgs e)`
- `protected override void OnResize(EventArgs e)`
- `private void initControls()`
- `private void SplitContainerMain_SplitterMoved(object sender, SplitterEventArgs e)`
- `private void moveSplitter()`
- `private void InitWorkView()`
- `private void InitWorkMenus()`
- `private void WorkView_Title_onSendDevice()`
- `private void OnGlobalModeChanged(object sender, eMode newMode)`
- `private void WorkView_Title_onViewModeChanged(object sender, eViewMode newViewMode)`
- `private void updateWorkView()`
- `private void updateWorkMenu()`
- `private void radioBtnMenu_CheckedChanged(object sender, EventArgs e)`
- `private void updataAll()`
- `private void btnOpenAxisFrm_Click(object sender, EventArgs e)`
- `private void WorkMenuMain_onOpenedData()`
- `public void workMenuReport_onReportMenuChanged(object sender, WorkMenu_Report.ReportMemuChangedEventArgs e)`
- `public void workMenuSend_onSendMenuEvent(object sender, EventArgs e)`
- `public void workMenuNC_onNCMenuChanged(object sender, WorkMenu_NC.NCMemuChangedEventArgs e)`
- `public void WorkView_Report_onChangedGroupViewReport(string groupName)`
- `private void onSaveText(object sender, EventArgs e)`

## FrmOpen
- `private void focusAndSelectAll(TextBox tb)`
- `private void btnOK_Click(object sender, EventArgs e)`
- `private void btnCancel_Click(object sender, EventArgs e)`
- `private void btnCMMDataFileOpen_Click(object sender, EventArgs e)`
- `private void btnImageFileOpen_Click(object sender, EventArgs e)`
- `private void btnCoordinateFileOpen_Click(object sender, EventArgs e)`
- `private void btnFeatureFileOpen_Click(object sender, EventArgs e)`
- `private void openFileDialog(TextBox tb, string title, string filter)`
- `private void setOperationPathName(string operationName)`
- `private void FrmOpen_Load(object sender, EventArgs e)`
- `private void comboBoxOperationName_SelectedIndexChanged(object sender, EventArgs e)`
- `private void comboColumn_SelectedIndexChanged(object sender, EventArgs e)`
- `private void button1_Click(object sender, EventArgs e)`

## FrmOpenNetwork

## FrmSaveReport
- `private void CheckAllNodes(TreeNodeCollection nodes, bool bCheck)`
- `private void SaveAllNodes(TreeNodeCollection nodes)`
- `private void btnSave_Click(object sender, EventArgs e)`
- `private void FrmSaveReport_Load(object sender, EventArgs e)`
- `private void InitTree()`
- `private void treeViewReport_AfterCheck(object sender, TreeViewEventArgs e)`
- `private void setChildChecked(TreeNode parent, bool isChecked)`
- `private void checkBoxApplyAllCheck_CheckedChanged(object sender, EventArgs e)`

## GlobalEvents
- 정적 상태: OnModeChanged:event Action<object, eMode>
- `public static void RaiseModeChanged(object sender, eMode mode)`

## IniControl
- 정적 상태: dicSectionConfig:Dictionary<string, Dictionary<string, string>>
- `public static extern bool WritePrivateProfileString(string lpAppName, string lpKeyName, string lpString, string lpFileName)`
- `public static extern uint GetPrivateProfileInt(string lpAppName, string lpKeyName, int nDefault, string lpFileName)`
- `public static extern int GetPrivateProfileString(string lpAppName, string lpKeyName, string lpDefault, StringBuilder lpReturnedString, int nSize, string lpFileName)`
- `public static extern int GetPrivateProfileSection(string lpAppName, byte[] lpszReturnBuffer, int nSize, string lpFileName)`
- `public static extern uint GetPrivateProfileSectionNames(byte[] lpSections, uint nSize, string lpFileName)`
- `public static bool LoadConfigData()`
- `public static string GetSectionConfig(string IpAppName, string IpKeyName)`
- `public static int ReadInteger(string fileName, string IpAppName, string IpKeyName, int Default)`
- `public static bool ReadBool(string fileName, string IpAppName, string IpKeyName)`
- `public static string getIni(string fileName, string IpAppName, string IpKeyName, string Default)`
- `public static string getIni(string fileName, string IpAppName, string IpKeyName)`
- `public static bool setIni(string fileName, string IpAppName, string IpKeyName, string IpValue)`
- `public static bool setIni(string filePath, string fileName, string IpAppName, string IpKeyName, string IpValue)`
- `public static List<string> GetKeys(string iniFile, string category)`
- `public static List<string> GetValue(string iniFile, string category)`
- `public static string[] GetSectionNames(string iniFile)`

## MachineControl
- `private void InitUI()`
- `private void LayoutControls()`
- `private Point SenderCenter()`
- `private Point MachineCenter(PictureBox m)`
- `private int MachineColumnCenterX(int colIndex, int cols)`
- `private int BackboneEndX()`
- `private int BackboneY()`
- `private void activeMachine(int machineIndex, bool bActive)`
- `public void SetMachineName(string name)`
- `public void Run(bool bStart = true)`
- `private void BlinkTimer_Tick(object sender, EventArgs e)`
- `protected override void OnPaint(PaintEventArgs e)`
- `private void DrawGlowRect(Graphics g, Rectangle rect, Color glowColor)`
- `private void DrawName(Graphics g, System.Windows.Forms.Control target, string text, bool bTop = false)`
- `private void MachineControl_Load(object sender, EventArgs e)`

## MenuRadioButton
- `public void MenuButton_MouseEnter(object sender, EventArgs e)`
- `public void MenuButton_MouseLeave(object sender, EventArgs e)`
- `public void MenuButton_CheckedChanged(object sender, EventArgs e)`
- `protected override void OnHandleCreated(EventArgs e)`
- `private void UpdateBackColor()`

## NCDiffBox
- `private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref POINT lParam)`
- `private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam)`
- `public void LoadContents(string[] orgContents, string[] modifyContents)`
- `public void HighlightLine(int lineIndex, Color highlightColor)`
- `public void HighlightDiffLine(bool bFanuc, int lineIndex, string orgLine, string modifyLine, Color highlightColor)`
- `private static List<AxisToken> GetChangedAxisTokens(bool bFanuc, string orgLine, string modifyLine)`
- `private static List<AxisToken> ParseAxisTokensByComma(string line)`
- `private static void addHash998Token(List<AxisToken> list, string line)`
- `private static void addAxisToken(List<AxisToken> list, string body, string[] tokens, int bodyStartPos, int index, char axis)`
- `private static List<AxisToken> ParseAxisTokens(string line)`
- `private void SyncVScroll()`
- `private void SyncHScroll(Message m)`
- `public bool ScrollLineToTop(string searchText)`

## NCUpdater
- 속성: static bool IsFanuc, static string LastSaveCoordinateFilePathName, static string LastSaveFeatureFilePathName, static string SavedCMMFilePathName
- 정적 상태: CoordinateNCFile:string, EncodingCoordinateNCFile:Encoding, OrgCoordinateNCLines:string[], ModifiedCoordinateNCLines:string[], ModifiedCoordinateNCLineIndex:List<int>, FeatureNCFile:string, EncodingFeatureNCFile:Encoding, OrgFeatureNCLines:string[], ModifiedFeatureNCLines:string[], ModifiedFeatureNCLineIndex:List<int>
- `public static void Update()`
- `private static int updateFeatureNCLines(string[] lines, int nStartLine, string targetGroupID, string targetFeatureID, float newX, float newY, float newZ)`
- `private static int updateCoodinateNCLines(string[] lines, int nStartLine, string targetID, float newX, float newY, float newZ)`
- `private static string replaceCoordPH(bool bCoordinate, string gLine, string groupID, string FeatureID, float newX, float newY, float newZ)`
- `private static string replaceCoordN(string gLine, string groupID, string FeatureID, float newX, float newY, float newZ)`
- `private static void getFeatureTranslationCoord(clsNCData.clsOperationGroup group, clsNCData.Feature feature, ref float newX, ref float newY, ref float newZ)`
- `public static void UpdateFeatureNCFile(string path, bool bClearData = true)`
- `private static void clearNCFileData()`
- `private static int updateAngleNCFile()`
- `public static void UpdateCoodinateNCFile(string path)`
- `public static void SaveNCFile()`

## OutputLog
- 정적 상태: OnLog:event Action<string>
- `public static void Write(string msg)`
- `public static void WriteToFile(string msg, string fileName, bool bUseDate = false)`
- `public static void AppendLogToFile(string msg, string fileName, bool bUseDate = false)`
- `public static void AttachTextBox(TextBox textBox)`

## Program
- `private static void Main()`

## RoundButton
- 속성: Color BorderColor, int BorderThickness, int CornerRadius
- `protected override void OnPaint(PaintEventArgs pevent)`
- `protected override void OnMouseEnter(EventArgs e)`
- `protected override void OnMouseLeave(EventArgs e)`
- `protected override void OnMouseDown(MouseEventArgs mevent)`
- `protected override void OnMouseUp(MouseEventArgs mevent)`

## ThemeColors

## WorkMenu_Main
- `private void WorkMenu_Main_Resize(object sender, EventArgs e)`
- `private void WorkMenu_Main_Load(object sender, EventArgs e)`
- `private void btnOpen_Click(object sender, EventArgs e)`
- `private void updateAngleGroupUI()`
- `private void comboBoxAngleGroup_SelectedIndexChanged(object sender, EventArgs e)`
- `private void checkedListBoxOperation_ItemCheck(object sender, ItemCheckEventArgs e)`
- `private void btnMatching_Click(object sender, EventArgs e)`
- `private Axis[] GetGroupAxis(string p_groupName, ref bool[] AxisIsInvertSign)`
- `private void roundButtonApply_Click(object sender, EventArgs e)`

## WorkMenu_NC
- `protected virtual void RaiseMenuSelectEvent(string opName, int index)`
- `private void WorkMenu_NC_Load(object sender, EventArgs e)`
- `private void WorkMenu_NC_Resize(object sender, EventArgs e)`
- `private void WorkMenu_NC_VisibleChanged(object sender, EventArgs e)`
- `private void updateOperationUI()`
- `private void select()`
- `private void comboBoxOperation_SelectedIndexChanged(object sender, EventArgs e)`
- `private void comboBoxFilter_SelectedIndexChanged(object sender, EventArgs e)`
- `private void btnSaveModifyNC_Click(object sender, EventArgs e)`
- `private void roundButtonSetting_Click(object sender, EventArgs e)`

## WorkMenu_Report
- `protected virtual void RaiseMenuSelectEvent(string opName, string featureID, clsNCData.Feature feature)`
- `private void WorkMenu_Report_Resize(object sender, EventArgs e)`
- `private void updateOperationUI()`
- `private void updateFeatureUI()`
- `private void updateAngleGroupUI()`
- `private void WorkMenu_Report_VisibleChanged(object sender, EventArgs e)`
- `private void WorkMenu_Report_Load(object sender, EventArgs e)`
- `private void comboBoxOperation_SelectedIndexChanged(object sender, EventArgs e)`
- `private void comboBoxFeature_SelectedIndexChanged(object sender, EventArgs e)`
- `public void WorkView_Report_onChangedGroupViewReport(string groupName)`
- `private void btnOperationMatching_Click(object sender, EventArgs e)`
- `private void initCheckedListBoxFeatureAll()`
- `private void addCheckedListBoxFeature(string opName)`
- `private void setFeatureCorrection(string OpName, string featureID, bool bFeatureCorrection)`
- `private void checkedListBoxFeatures(int nOperationIndex, bool bChecked)`
- `private bool isActiveFeatureMatching()`
- `private void comboBoxAngleGroup_SelectedIndexChanged(object sender, EventArgs e)`
- `private void checkedListBoxOperation_ItemCheck(object sender, ItemCheckEventArgs e)`
- `private void btnFeatureMatching_Click(object sender, EventArgs e)`

## WorkMenu_Send
- `protected virtual void RaiseSendMenuEvent()`
- `private void WorkMenu_Send_Resize(object sender, EventArgs e)`
- `private void labelAddress_VisibleChanged(object sender, EventArgs e)`
- `private string getOperationName()`
- `private void updateUI()`
- `private void btnSend_Click(object sender, EventArgs e)`

## WorkView_MainCMMData
- `private void WorkView_MainCMMData_Resize(object sender, EventArgs e)`
- `private void WorkView_MainCMMData_Load(object sender, EventArgs e)`
- `public void UpdateViewerContents()`
- `private void changeMeasurementList(clsCMMData.Feature feature)`
- `private void listViewFeature_SelectedIndexChanged(object sender, EventArgs e)`

## WorkView_MainNCData
- `private void WorkView_MainNCData_Load(object sender, EventArgs e)`
- `public void UpdateViewerContents()`

## WorkView_MainResult

## WorkView_NC
- `private void WorkView_NC_Resize(object sender, EventArgs e)`
- `public void onNCMenuChanged(object sender, WorkMenu_NC.NCMemuChangedEventArgs e)`
- `private void highlightLine(RichTextBox rtb, int lineIndex, Color highlightColor)`
- `private void updateUI()`
- `private void WorkView_NC_VisibleChanged(object sender, EventArgs e)`

## WorkView_Report
- `public void sendChangedGroupViewReport(string groupName)`
- `private void WorkView_Report_Load(object sender, EventArgs e)`
- `private void addImageItem(string path, string cuttingNo)`
- `private void updateOperationImage(string operationName)`
- `private void WorkView_Report_Resize(object sender, EventArgs e)`
- `private string getOKResultText(float upperToleranceLimit, float lowerToleranceLimit, float correctedDivation)`
- `private void addCMMDataFeature(clsNCData.clsOperationGroup group, string groupID, clsNCData.Feature feature, ref int nErrorCoordNC)`
- `private void resetComboBoxNGItem()`
- `public void UpdateUI()`
- `private void WorkView_Report_VisibleChanged(object sender, EventArgs e)`
- `public void onReportMenuChanged(object sender, WorkMenu_Report.ReportMemuChangedEventArgs e)`
- `private void btnRetryMatching_Click(object sender, EventArgs e)`
- `private void comboBoxNG_SelectedIndexChanged(object sender, EventArgs e)`

## WorkView_Send
- `private string getOperationName()`
- `public async void onSend(object sender, EventArgs e)`
- `private async Task send()`
- `public async Task DelayAsync(int ms = 1000)`
- `private void addTextToStatus(string text, Color color)`
- `private void WorkView_Send_VisibleChanged(object sender, EventArgs e)`
- `private async Task<string> uploadResult(string serverUrl)`

## WorkView_Title
- `public void updateControl(eMode eNewMode)`
- `private void WorkView_Title_Resize(object sender, EventArgs e)`
- `private void WorkView_Title_Load(object sender, EventArgs e)`
- `private void btnPrev_Click(object sender, EventArgs e)`
- `private void btnNext_Click(object sender, EventArgs e)`
- `private void radioBtnMainMenuCMMData_CheckedChanged(object sender, EventArgs e)`
- `private void radioBtnMainMenuNCData_CheckedChanged(object sender, EventArgs e)`
- `private void radioBtnMainMenuResult_CheckedChanged(object sender, EventArgs e)`
- `private void changeMainViewMenu(eViewMode newViewMode)`
- `public void SetCheckMainViewMenu(eViewMode newViewMode)`

## clsCMMData
- 정적 상태: dicFeatures:Dictionary<int, Feature>, opendCMMData:string
- `public static int GetKeyByFeature(Feature targetFeature)`
- `public static List<Feature> FindFeature(string ID)`
- `private static void clearDicFeatures()`
- `private static FEATURE_TYPE getFeatureTypeFromLine(string line)`
- `public static void LoadCMMData(string filePathName, string keyMatching = "<▶")`

## clsCommon
- `public static string GetDataPath()`
- `public static string GetLogDataPath()`
- `public static bool HasDuplicateIgnoringSign(string x, string y, string z)`
- `public static string convertAxisToString(Axis axis)`
- `public static bool IsEqualDiameter(string srcDia, float targetDia)`
- `public static float ConvertTapDrillToDrill(string tapDrillInfo)`
- `public static string FormatValue(double val)`
- `public static Encoding DetectEncoding(string path)`
- `public static bool IsValidUtf8(byte[] bytes)`
- `public static float SafeParseFloat(string value)`
- `public static float TruncateTo2(float value)`
- `public static List<float> ParseDiameters(string ncDiameter, char chSeperate)`
- `public static PointF ConvertVector3ToPointF(Vector3 vPt)`
- `public static bool IsValidPointF(PointF pt)`
- `public static float FindValidValue(Vector3 value)`
- `public static bool IsValidValue(float fValue)`
- `public static float GetBestTranslation(List<clsRefCMMMeasurementInfo> infoList)`
- `public static PointF GetBestTranslation(List<PointF> nominalPts, List<PointF> measuredPts)`
- `public static float GetPlaneZCorrection(List<float> nominalZ, List<float> measuredZ)`

## clsLicense
- `public static bool CheckLicense()`

## clsNCData
- 정적 상태: dicHoleChart:Dictionary<string, List<clsHoleChart>>, dicAngleGroup:Dictionary<string, clsAngleGroup>, listOriginalGCodeLine:List<string>, dicOperationGroup:Dictionary<string, clsOperationGroup>, encodingFile:Encoding, openedFilePathName:string, openedCoordinateFilePathName:string, openedFeatureFilePathName:string, encodingCoordinateFile:Encoding, encodingFeatureFile:Encoding, openedImageFolderPathName:string, TotalcomputedCount:int, NGcomputedCount:int, ErrorcomputedCount:int, OKsecondMatchingCount:int, NGcomputedGroupList:List<string>, MeasuredTime:string, LineName:string, LineNumber:string, UnitNumber:string, IsComputedbyOnlyFeature:bool, IsComputedbySecondMatching:bool, ComputeStepCount:int, IsSaveTranslationFile:bool
- `private static void clearAll()`
- `public static void LoadTranslationData(string coordinateFilePathName, string featureFilePathName)`
- `public static string CombineOPNameHoleChart(string opName, string machiningType, string angle, string toolName)`
- `private static void loadHoleChartData(string filePathName, string LineNumber)`
- `private static void loadGroupData(string filePathName, bool bFanuc)`
- `private static void addGroupInfo(string line, clsOperationGroup group)`
- `private static void createAngleGroup()`
- `private static string findAngleTranslationBlockName(string line, bool bFanuc)`
- `private static void addAngleTranslationBlockName()`
- `private static void createOperationGroup()`
- `public static List<string> TokenizeLine(string line)`
- `public static void FindXYZFromTokens(List<string> tokens, out string strX, out string strY, out string strZ)`
- `public static void CleanAndParseXYZ(string strX, string strY, string strZ, out float x, out float y, out float z)`
- `private static float ParseCleanValue(string input)`
- `private static NcType detectNcType(string line)`
- `private static bool IsFileWithFanuc(string filePathName)`
- `private static float getCorrectedResult(float correctedDeviation, float lowerTolerance, float upperTolerance)`
- `private static CorrectedResultFeature addCorrectedResult(clsOperationGroup group, Feature feature, string strName, float translationValueAngle, float translationValueCoordinate, float translationValueFeature, clsCMMData.Measurement measurement)`
- `public static void MakeResultData()`
- `private static void FilterByErrorThreshold(List<clsRefCMMMeasurementInfo> sourceList, List<clsRefCMMMeasurementInfo> errorList, double errorThreshold)`
- `public static List<clsRefCMMMeasurementInfo> SelectCMMListByCorrectRate(List<clsRefCMMMeasurementInfo> cmmList, float correct_rate, ref List<clsRefCMMMeasurementInfo> needUnitXList)`
- `public static List<clsRefCMMMeasurementInfo> CollectByMinCorrectRate(List<clsRefCMMMeasurementInfo> cmmList, float min_correct_rate)`
- `private static void clearComputeTranslationOperationGroup()`
- `private static void clearComputeTranslationItems()`
- `private static void computeTranslationAngleGroup(List<clsRefCMMMeasurementInfo> cmmList, clsAngleGroup group)`
- `private static void computeTranslationOperationGroup(List<clsRefCMMMeasurementInfo> cmmList, clsOperationGroup group)`
- `public static void ComputeTranslationFeature()`
- `public static void ComputeMatchDataAngleGroup()`
- `private static void updateCheckedCalcOperaton()`
- `public static void ComputeMatchDataOperationGroup()`
- `private static void applyPriorityOperation()`
- `private static void replaceTranslationCoordAsPriority(string topPriorityTool, clsOperationGroup targetGroup)`
- `public static void MappingNCDataWithCMMData()`
- `public static bool IsEqualDiameter(string ncDiameter, clsCMMData.Feature featureCMMData)`

## clsRefCMMMeasurementInfo
- 속성: bool IsErrorThreshold, clsCMMData.Measurement Measurement, string FeatureID
