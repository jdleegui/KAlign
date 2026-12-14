using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using HDIALicense;

namespace HDIA
{
	public static class Msg { public static void Show(string s) { OutputLog.Write("[MessageBox] " + s); } }

	public static class clsNCData
	{
		public class clsHoleChart
		{
			public string HoleName { get; set; }

			public List<string> ToolList { get; set; }

			public string TopPriorityTool { get; set; }

			public clsHoleChart()
			{
				HoleName = "";
				TopPriorityTool = "";
				ToolList = new List<string>();
			}
		}

		public class ResultCorrectedTagInfo
		{
			public CorrectedResultFeature resultItem { get; set; }

			public string groupID { get; set; }

			public clsOperationGroup group { get; set; }

			public Feature feature { get; set; }
		}

		public class CorrectedResultFeature
		{
			public string CMMFeatureID { get; set; }

			public string CMMParameterName { get; set; }

			public float CMMMeasuredValue { get; set; }

			public float CMMNominalValue { get; set; }

			public float CMMUpperToleranceLimit { get; set; }

			public float CMMLowerToleranceLimit { get; set; }

			public float CMMDeviation { get; set; }

			public string CMMResult { get; set; }

			public float TranslationValueAngle { get; set; }

			public float TranslationValue1st { get; set; }

			public float TranslationValue2nd { get; set; }

			public float CorrectedValue { get; set; }

			public float CorrectedDivation { get; set; }

			public float CorrectedResult { get; set; }

			public bool CorrectedResultOK { get; set; }

			public bool IsErrorMeasurementAngle { get; set; }

			public bool IsErrorMeasurementCoordinate { get; set; }

			public bool IsErrorMeasurementFeature { get; set; }

			public CorrectedResultFeature()
			{
				CMMFeatureID = "";
				CMMParameterName = "";
				CMMMeasuredValue = float.NaN;
				CMMNominalValue = float.NaN;
				CMMUpperToleranceLimit = float.NaN;
				CMMLowerToleranceLimit = float.NaN;
				CMMDeviation = float.NaN;
				CMMResult = "";
				TranslationValueAngle = float.NaN;
				TranslationValue1st = float.NaN;
				TranslationValue2nd = float.NaN;
				CorrectedValue = float.NaN;
				CorrectedDivation = float.NaN;
				CorrectedResult = float.NaN;
				CorrectedResultOK = false;
				IsErrorMeasurementAngle = false;
				IsErrorMeasurementCoordinate = false;
				IsErrorMeasurementFeature = false;
			}
		}

		public class Feature
		{
			public List<clsCMMData.Feature> RefCMMDataFeatureList;

			public List<CorrectedResultFeature> CorrectedResultList;

			public List<float> TranslationCMMXList;

			public List<float> TranslationCMMYList;

			public List<float> TranslationCMMZList;

			public float TranslationCMMAvrX;

			public float TranslationCMMAvrY;

			public float TranslationCMMAvrZ;

			public List<clsRefCMMMeasurementInfo> CmmErrorThresholdList;

			public string ID { get; set; }

			public bool IsFeatureCorrection { get; set; }

			public bool IsSave { get; set; }

			public float ErrorThreshold { get; set; }

			public Feature()
			{
				ID = string.Empty;
				CorrectedResultList = new List<CorrectedResultFeature>();
				RefCMMDataFeatureList = new List<clsCMMData.Feature>();
				ErrorThreshold = 100f;
				TranslationCMMXList = new List<float>();
				TranslationCMMYList = new List<float>();
				TranslationCMMZList = new List<float>();
				CmmErrorThresholdList = new List<clsRefCMMMeasurementInfo>();
				TranslationCMMAvrX = float.NaN;
				TranslationCMMAvrY = float.NaN;
				TranslationCMMAvrZ = float.NaN;
				IsSave = true;
				IsFeatureCorrection = false;
			}

			public void ClearComputeData()
			{
				CorrectedResultList.Clear();
				TranslationCMMXList.Clear();
				TranslationCMMYList.Clear();
				TranslationCMMZList.Clear();
				TranslationCMMAvrX = float.NaN;
				TranslationCMMAvrY = float.NaN;
				TranslationCMMAvrZ = float.NaN;
				CmmErrorThresholdList.Clear();
			}
		}

		public class clsOperationGroup
		{
			public List<clsRefCMMMeasurementInfo> CmmErrorThresholdList;

			public List<Feature> Features { get; set; }

			public string MachiningType { get; set; }

			public string Diameter { get; set; }

			public string AngleA { get; set; }

			public string AngleB { get; set; }

			public string GroupCuttingNo { get; set; }

			public float ErrorThreshold { get; set; }

			public float TranslationCMMX { get; set; }

			public float TranslationCMMY { get; set; }

			public float TranslationCMMZ { get; set; }

			public Axis AixsTranslationCMMXToNC { get; set; }

			public Axis AixsTranslationCMMYToNC { get; set; }

			public Axis AixsTranslationCMMZToNC { get; set; }

			public bool IsTranslationInvertSignX { get; set; }

			public bool IsTranslationInvertSignY { get; set; }

			public bool IsTranslationInvertSignZ { get; set; }

			public bool IsSave { get; set; }

			public clsOperationGroup()
			{
				MachiningType = string.Empty;
				Diameter = string.Empty;
				AngleA = string.Empty;
				AngleB = string.Empty;
				GroupCuttingNo = string.Empty;
				Features = new List<Feature>();
				AixsTranslationCMMXToNC = Axis.None;
				AixsTranslationCMMYToNC = Axis.None;
				AixsTranslationCMMZToNC = Axis.None;
				ErrorThreshold = 100f;
				CmmErrorThresholdList = new List<clsRefCMMMeasurementInfo>();
				TranslationCMMX = float.NaN;
				TranslationCMMY = float.NaN;
				TranslationCMMZ = float.NaN;
				IsTranslationInvertSignX = false;
				IsTranslationInvertSignY = false;
				IsTranslationInvertSignZ = false;
				IsSave = true;
			}

			public void ClearComputeData()
			{
				TranslationCMMX = float.NaN;
				TranslationCMMY = float.NaN;
				TranslationCMMZ = float.NaN;
				CmmErrorThresholdList.Clear();
			}

			public Feature FindFeature(string featureName)
			{
				foreach (Feature feature in Features)
				{
					if (feature.ID == featureName)
					{
						return feature;
					}
				}
				return null;
			}

			public void SetAxisOperation(Axis axisX, Axis axisY, Axis axisZ)
			{
				AixsTranslationCMMXToNC = axisX;
				AixsTranslationCMMYToNC = axisY;
				AixsTranslationCMMZToNC = axisZ;
			}

			public void SetAxisOperationInvertSign(bool bInvertSignX, bool bInvertSignY, bool bInvertSignZ)
			{
				IsTranslationInvertSignX = bInvertSignX;
				IsTranslationInvertSignY = bInvertSignY;
				IsTranslationInvertSignZ = bInvertSignZ;
			}
		}

		public class clsAngleGroup
		{
			public class OperationItem
			{
				public string OpName { get; set; }

				public bool CalcInAngle { get; set; }

				public bool CalcInOperation { get; set; }

				public OperationItem()
				{
					OpName = "";
					CalcInAngle = true;
					CalcInOperation = true;
				}
			}

			public List<clsRefCMMMeasurementInfo> CmmErrorThresholdList;

			public List<OperationItem> OperationKeyList { get; set; }

			public float TranslationCMMX { get; set; }

			public float TranslationCMMY { get; set; }

			public float TranslationCMMZ { get; set; }

			public float ErrorThreshold { get; set; }

			public string BlockName { get; set; }

			public clsAngleGroup()
			{
				TranslationCMMX = float.NaN;
				TranslationCMMY = float.NaN;
				TranslationCMMZ = float.NaN;
				OperationKeyList = new List<OperationItem>();
				CmmErrorThresholdList = new List<clsRefCMMMeasurementInfo>();
				CmmErrorThresholdList.Clear();
				ErrorThreshold = 100f;
				BlockName = "";
			}

			public void ClearComputeData()
			{
				TranslationCMMX = float.NaN;
				TranslationCMMY = float.NaN;
				TranslationCMMZ = float.NaN;
			}

			public bool IsCalcInAngle(string opName)
			{
				foreach (OperationItem operationKey in OperationKeyList)
				{
					if (opName == operationKey.OpName)
					{
						return operationKey.CalcInAngle;
					}
				}
				return false;
			}

			public bool IsCalcInOperation(string opName)
			{
				foreach (OperationItem operationKey in OperationKeyList)
				{
					if (opName == operationKey.OpName)
					{
						return operationKey.CalcInOperation;
					}
				}
				return false;
			}
		}

		private enum NcType
		{
			Unknown,
			Fanuc,
			Siemens
		}

		public static Dictionary<string, List<clsHoleChart>> dicHoleChart = new Dictionary<string, List<clsHoleChart>>();

		public static Dictionary<string, clsAngleGroup> dicAngleGroup = new Dictionary<string, clsAngleGroup>();

		public static List<string> listOriginalGCodeLine = new List<string>();

		public static Dictionary<string, clsOperationGroup> dicOperationGroup = new Dictionary<string, clsOperationGroup>();

		public static Encoding encodingFile = Encoding.Default;

		public static string openedFilePathName = "";

		public static string openedCoordinateFilePathName = "";

		public static string openedFeatureFilePathName = "";

		public static Encoding encodingCoordinateFile = Encoding.Default;

		public static Encoding encodingFeatureFile = Encoding.Default;

		public static string openedImageFolderPathName = "";

		public static int OrgNGcomputedCount = 0;

		public static int TotalcomputedCount = 0;

		public static int NGcomputedCount = 0;

		public static int ErrorcomputedCount = 0;

		public static int OKsecondMatchingCount = 0;

		public static List<string> NGcomputedGroupList = new List<string>();

		public static string MeasuredTime = "";

		public static string OperationName = "";

		public static string OperationColumn = "";

		public static string MachineNumber = "";

		public static bool IsComputedbyOnlyFeature = false;

		public static bool IsComputedbySecondMatching = false;

		public static int ComputeStepCount = 0;

		public static bool IsSaveTranslationFile = false;

		public static bool IsOpendNewData = false;

		public static Dictionary<string, float> tmpAngleErrorThreshold = new Dictionary<string, float>();

		private static void clearAll()
		{
			foreach (clsOperationGroup value in dicOperationGroup.Values)
			{
				value.Features.Clear();
			}
			dicOperationGroup.Clear();
			dicAngleGroup.Clear();
			tmpAngleErrorThreshold.Clear();
			listOriginalGCodeLine.Clear();
			dicHoleChart.Clear();
			ComputeStepCount = 0;
			IsSaveTranslationFile = false;
		}

		public static void LoadTranslationData(string coordinateFilePathName, string featureFilePathName)
		{
			clearAll();
			if (!File.Exists(coordinateFilePathName))
			{
				OutputLog.Write(clsLocale.GetString("IDS_MSG_NOT_EXIST_COORDINATE_NC_FILE") + coordinateFilePathName);
				return;
			}
			if (!File.Exists(featureFilePathName))
			{
				OutputLog.Write(clsLocale.GetString("IDS_MSG_NOT_EXIST_FEATURE_NC_FILE") + featureFilePathName);
				return;
			}
			openedCoordinateFilePathName = Path.Combine(clsCommon.GetDataPath(), Path.GetFileName(coordinateFilePathName));
			File.Copy(coordinateFilePathName, openedCoordinateFilePathName, overwrite: true);
			if (!File.Exists(openedCoordinateFilePathName))
			{
				OutputLog.Write(clsLocale.GetString("IDS_MSG_FAIL_LOAD_COORDINATE_NC_FILE") + coordinateFilePathName);
				return;
			}
			encodingCoordinateFile = clsCommon.DetectEncoding(openedCoordinateFilePathName);
			openedFeatureFilePathName = Path.Combine(clsCommon.GetDataPath(), Path.GetFileName(featureFilePathName));
			File.Copy(featureFilePathName, openedFeatureFilePathName, overwrite: true);
			if (!File.Exists(openedFeatureFilePathName))
			{
				OutputLog.Write(clsLocale.GetString("IDS_MSG_FAIL_LOAD_FEATURE_NC_FILE") + featureFilePathName);
				return;
			}
			encodingFeatureFile = clsCommon.DetectEncoding(openedFeatureFilePathName);
			loadGroupData(openedFeatureFilePathName, IsFileWithFanuc(openedFeatureFilePathName));
			loadHoleChartData(Env.StartupPath + "\\HoleChart.xml", OperationName);
			OutputLog.Write("[" + coordinateFilePathName + "] " + clsLocale.GetString("IDS_MSG_COMPLETE_LOAD_NC_FILE"));
			OutputLog.Write("[" + featureFilePathName + "] " + clsLocale.GetString("IDS_MSG_COMPLETE_LOAD_NC_FILE"));
		}

		public static string CombineOPNameHoleChart(string opName, string machiningType, string angle, string toolName)
		{
			string text = $"{opName}_{machiningType}";
			if (dicHoleChart.ContainsKey(angle))
			{
				foreach (clsHoleChart item in dicHoleChart[angle])
				{
					if (item.ToolList.Contains(toolName))
					{
						text += $"_{item.HoleName}";
						if (toolName == item.TopPriorityTool)
						{
							text += "*";
						}
					}
				}
				return text;
			}
			return text;
		}

		private static void loadHoleChartData(string filePathName, string LineNumber)
		{
			if (!File.Exists(filePathName))
			{
				OutputLog.Write(clsLocale.GetString("IDS_MSG_NOT_EXIST_HOLECHART_FILE").Replace("{filePathName}", filePathName));
			}
			else
			{
				if (string.IsNullOrEmpty(LineNumber))
				{
					return;
				}
				dicHoleChart.Clear();
				XmlDocument xmlDocument = new XmlDocument();
				xmlDocument.Load(filePathName);
				string text = $"/HoleChart/OP{int.Parse(LineNumber).ToString()}";
				XmlNode xmlNode = xmlDocument.SelectSingleNode(text);
				if (xmlNode != null)
				{
					foreach (XmlNode childNode in xmlNode.ChildNodes)
					{
						if (childNode.NodeType == XmlNodeType.Element)
						{
							XmlNodeList xmlNodeList = childNode.SelectNodes("ITEM");
							if (xmlNodeList.Count > 0)
							{
								string key = childNode.Name.Substring(1);
								List<clsHoleChart> list = new List<clsHoleChart>();
								foreach (XmlNode item in xmlNodeList)
								{
									clsHoleChart clsHoleChart = new clsHoleChart();
									clsHoleChart.HoleName = ((item.Attributes["HOLE"] != null) ? item.Attributes["HOLE"].Value : "");
									clsHoleChart.TopPriorityTool = ((item.Attributes["TOP_PRIORITY"] != null) ? item.Attributes["TOP_PRIORITY"].Value : "");
									string[] array = ((item.Attributes["TOOL_LIST"] != null) ? item.Attributes["TOOL_LIST"].Value : "").Split(new char[1] { ',' }, StringSplitOptions.RemoveEmptyEntries);
									foreach (string text2 in array)
									{
										clsHoleChart.ToolList.Add(text2.Trim());
									}
									list.Add(clsHoleChart);
								}
								if (!dicHoleChart.ContainsKey(key))
								{
									dicHoleChart.Add(key, list);
								}
								else
								{
									dicHoleChart[key] = list;
								}
							}
						}
					}
					return;
				}
				OutputLog.Write(clsLocale.GetString("IDS_MSG_NOT_EXIST_NODE").Replace("{nodeName}", text));
			}
		}

		private static void loadGroupData(string filePathName, bool bFanuc)
		{
			NCUpdater.IsFanuc = bFanuc;
			OperationName = "";
			createOperationGroup();
			createAngleGroup();
			if (string.IsNullOrEmpty(OperationName))
			{
				Msg.Show(clsLocale.GetString("IDS_MSG_ERR_SN"));
			}
		}

		private static void addGroupInfo(string line, clsOperationGroup group)
		{
			if (string.IsNullOrEmpty(line))
			{
				return;
			}
			int num = line.IndexOf('(');
			int num2 = line.LastIndexOf(')');
			if (num < 0 || num2 <= num)
			{
				return;
			}
			string[] array = line.Substring(num + 1, num2 - num - 1).Replace("\"", "").Split(',');
			if (array.Length == 0)
			{
				return;
			}
			string text = array[0].Trim();
			if (text.Length == 0)
			{
				return;
			}
			string[] array2 = text.Split(' ');
			if (array2.Length == 0)
			{
				return;
			}
			group.GroupCuttingNo = array2[0];
			if (array2.Length > 1)
			{
				for (int i = 1; i < array2.Length; i++)
				{
					if (group.MachiningType.Length > 0)
					{
						group.MachiningType += " ";
					}
					group.MachiningType += array2[i];
				}
			}
			if (array.Length >= 2)
			{
				group.Diameter = array[1].Trim();
			}
			string text2 = array[array.Length - 1].Trim();
			if (text2.Length >= 2)
			{
				char c = text2[0];
				string text3 = text2.Substring(1);
				switch (c)
				{
				case 'A':
					group.AngleA = text3;
					break;
				case 'B':
					group.AngleB = text3;
					break;
				}
			}
		}

		private static void createAngleGroup()
		{
			if (dicOperationGroup.Count == 0)
			{
				return;
			}
			if (dicAngleGroup.Count > 0)
			{
				dicAngleGroup.Clear();
			}
			foreach (KeyValuePair<string, clsOperationGroup> item in dicOperationGroup)
			{
				string key = item.Key;
				clsOperationGroup value = item.Value;
				string text = (string.IsNullOrEmpty(value.AngleB) ? value.AngleA : value.AngleB);
				if (!string.IsNullOrEmpty(text))
				{
					if (!dicAngleGroup.ContainsKey(text))
					{
						dicAngleGroup.Add(text, new clsAngleGroup());
					}
					clsAngleGroup.OperationItem operationItem = new clsAngleGroup.OperationItem();
					operationItem.OpName = key;
					dicAngleGroup[text].OperationKeyList.Add(operationItem);
				}
			}
			addAngleTranslationBlockName();
			foreach (KeyValuePair<string, float> item2 in tmpAngleErrorThreshold)
			{
				if (dicAngleGroup.ContainsKey(item2.Key))
				{
					dicAngleGroup[item2.Key].ErrorThreshold = item2.Value;
				}
			}
		}

		private static string findAngleTranslationBlockName(string line, bool bFanuc)
		{
			string text = (bFanuc ? "N" : "PH");
			string text2 = text;
			string text3 = text;
			if (IniControl.dicSectionConfig.ContainsKey("Output"))
			{
				if (IniControl.dicSectionConfig["Output"].ContainsKey("AngleWriteStart"))
				{
					text2 += IniControl.dicSectionConfig["Output"]["AngleWriteStart"];
				}
				if (IniControl.dicSectionConfig["Output"].ContainsKey("AngleWriteEnd"))
				{
					text3 += IniControl.dicSectionConfig["Output"]["AngleWriteEnd"];
				}
			}
			if (!line.StartsWith(text))
			{
				return null;
			}
			int num = int.Parse(text2.Substring(text.Length));
			int num2 = int.Parse(text3.Substring(text.Length));
			Match match = Regex.Match(line, "^(N|PH)(\\d+)");
			if (!match.Success)
			{
				return null;
			}
			string value = match.Value;
			int num3 = int.Parse(match.Groups[2].Value);
			if (num3 >= num && num3 <= num2)
			{
				return value;
			}
			return null;
		}

		private static void addAngleTranslationBlockName()
		{
			using (StreamReader streamReader = new StreamReader(openedCoordinateFilePathName))
			{
				string text;
				while ((text = streamReader.ReadLine()) != null)
				{
					string text2 = findAngleTranslationBlockName(text, NCUpdater.IsFanuc);
					if (string.IsNullOrEmpty(text2))
					{
						continue;
					}
					if (NCUpdater.IsFanuc)
					{
						int num = text.IndexOf('(');
						int num2 = text.IndexOf(')');
						if (num < 0 || num2 <= num)
						{
							continue;
						}
						string[] array = text.Substring(num + 1, num2 - num - 1).Split(',');
						if (array.Length >= 3 && !array[1].Trim().ToUpper().Contains("SPARE OFFSET"))
						{
							string key = array[2].Trim().Substring(1);
							if (dicAngleGroup.ContainsKey(key))
							{
								dicAngleGroup[key].BlockName = text2;
							}
						}
						continue;
					}
					string text3 = streamReader.ReadLine();
					if (string.IsNullOrEmpty(text3))
					{
						continue;
					}
					string text4 = text3.TrimStart();
					if (!text4.StartsWith("MSG(") && !text4.StartsWith("MSG ("))
					{
						continue;
					}
					int num3 = text4.IndexOf('(');
					int num4 = text4.IndexOf(')');
					if (num3 < 0 || num4 <= num3)
					{
						continue;
					}
					string[] array2 = text4.Substring(num3 + 1, num4 - num3 - 1).Replace("\"", "").Split(',');
					if (array2.Length >= 3 && !array2[1].Trim().ToUpper().Contains("SPARE OFFSET"))
					{
						string key2 = array2[2].Trim().Substring(1);
						if (dicAngleGroup.ContainsKey(key2))
						{
							dicAngleGroup[key2].BlockName = text2;
						}
					}
				}
			}
		}

		public static string FindColumnFromMachineNumber(int machineNum)
		{
			string key = "Line_" + OperationName;
			if (IniControl.dicSectionConfig.ContainsKey(key))
			{
				foreach (KeyValuePair<string, string> item in IniControl.dicSectionConfig[key])
				{
					string key2 = item.Key;
					string[] array = item.Value.Split(',');
					string s = ((array.Length != 0) ? array[0].Trim() : "");
					string s2 = ((array.Length > 1) ? array[1].Trim() : "");
					int num = int.Parse(s);
					int num2 = int.Parse(s2);
					if (machineNum >= num && machineNum <= num2)
					{
						return key2;
					}
				}
			}
			return "";
		}

		public static void makeOperationInfo(string opName, string machineNum)
		{
			OperationName = opName;
			string key = "Line_" + opName;
			MachineNumber = "";
			if (IniControl.dicSectionConfig.ContainsKey(key))
			{
				foreach (KeyValuePair<string, string> item in IniControl.dicSectionConfig[key])
				{
					string key2 = item.Key;
					string[] array = item.Value.Split(',');
					string s = ((array.Length != 0) ? array[0].Trim() : "");
					string s2 = ((array.Length > 1) ? array[1].Trim() : "");
					int num = clsCommon.AlphabetToNumber(machineNum);
					int num2 = int.Parse(s);
					int num3 = int.Parse(s2);
					if (num >= num2 && num <= num3)
					{
						OperationColumn = key2;
						MachineNumber = num.ToString("D2");
						break;
					}
				}
			}
			if (string.IsNullOrEmpty(MachineNumber))
			{
				Msg.Show(clsLocale.GetString("IDS_MSG_EMPTY_MACHINE_NUMBER"));
			}
		}

		private static void updateLicense(string cp_code, string opName)
		{
			string licenseFilePath = Lincense.GetLicenseFilePath();
			string empty = string.Empty;
			NCUpdater.CPCodeOK = false;
			NCUpdater.OperationOK = false;
			if (File.Exists(licenseFilePath))
			{
				empty = File.ReadAllText(licenseFilePath, Encoding.UTF8);
				string text = Lincense.DecryptLicense(cp_code, empty);
				if (!string.IsNullOrEmpty(text))
				{
					NCUpdater.CPCodeOK = true;
					if (Lincense.IsValidOperationLicecse(text, opName))
					{
						NCUpdater.OperationOK = true;
					}
				}
			}
			if (!NCUpdater.CPCodeOK)
			{
				Msg.Show(clsLocale.GetString("IDS_MSG_ERR_CPCODE"));
			}
			else if (!NCUpdater.OperationOK)
			{
				Msg.Show(clsLocale.GetString("IDS_MSG_ERR_OPERATION"));
			}
		}

		public static void parsSN(string line)
		{
			if (string.IsNullOrWhiteSpace(line))
			{
				return;
			}
			Match match = Regex.Match(line, "\\(SN=(?<sn>[A-Za-z0-9]+)\\)");
			if (!match.Success)
			{
				return;
			}
			string value = match.Groups["sn"].Value;
			if (value.Length != 28)
			{
				OutputLog.Write(clsLocale.GetString("IDS_MSG_ERR_SN_LENGTH").Replace("{length}", value.Length.ToString()));
				return;
			}
			OutputLog.Write(clsLocale.GetString("IDS_MSG_CURRENT_SN").Replace("{line}", value));
			string text = value.Substring(0, 3);
			string text2 = value.Substring(3, 2);
			string text3 = value.Substring(5, 3);
			string text4 = value.Substring(8, 2);
			string text5 = value.Substring(10, 3);
			string text6 = value.Substring(13, 9);
			string text7 = value.Substring(22, 2);
			string text8 = value.Substring(24, 4);
			makeOperationInfo(text3, text4);
			updateLicense(text + text2, OperationName);
			int num = int.Parse(text8);
			if (num == 0)
			{
				NCUpdater.IsInitialSirialNumber = true;
			}
			else
			{
				NCUpdater.IsInitialSirialNumber = false;
			}
			string text9 = ((num == 0) ? "GI" : "GC");
			string text10 = ((num == 0) ? "WI" : "WC");
			string text11 = (num + 1).ToString("D4");
			string text12 = "D" + DateTime.Now.ToString("yyyyMMdd");
			NCUpdater.OldCoordinateFileSirialNumber = text + text2 + text3 + text4 + text5 + text6 + text10 + text8;
			NCUpdater.OldFeatureFileSirialNumber = value;
			if (text7 != "HI" && text7 != "HB" && text7 != "HC")
			{
				Msg.Show(clsLocale.GetString("IDS_MSG_ERR_SN_SPEC"));
			}
			NCUpdater.NewCoordinateFileSirialNumber = text + text2 + text3 + text4 + text5 + text12 + "WC" + text11;
			NCUpdater.NewFeatureFileSirialNumber = text + text2 + text3 + text4 + text5 + text12 + "HC" + text11;
			NCUpdater.OldCMMFileSirialNumber = text + text2 + text3 + text4 + text5 + text6 + text9 + text8;
			string text13 = Path.Combine(Path.GetDirectoryName(clsCMMData.opendCMMData), "result");
			Directory.CreateDirectory(text13);
			string path = NCUpdater.OldCMMFileSirialNumber + ".TXT";
			NCUpdater.SavedCMMFilePathName = Path.Combine(text13, path);
			NCUpdater.IsClickedFinalSendButton = false;
			File.Copy(clsCMMData.opendCMMData, NCUpdater.SavedCMMFilePathName, overwrite: true);
			if (File.Exists(NCUpdater.SavedCMMFilePathName))
			{
				Encoding encoding = clsCommon.DetectEncoding(NCUpdater.SavedCMMFilePathName);
				List<string> list = new List<string>(File.ReadAllLines(NCUpdater.SavedCMMFilePathName, encoding));
				string text14 = "SN=" + NCUpdater.OldCMMFileSirialNumber;
				if (list.Count > 0 && list[0].StartsWith("SN=", StringComparison.OrdinalIgnoreCase))
				{
					list[0] = text14;
				}
				else
				{
					list.Insert(0, text14);
				}
				File.WriteAllLines(NCUpdater.SavedCMMFilePathName, list, encoding);
			}
		}

		private static void createOperationGroup()
		{
			if (!File.Exists(openedFeatureFilePathName) || !File.Exists(openedCoordinateFilePathName))
			{
				return;
			}
			using (StreamReader streamReader = new StreamReader(openedFeatureFilePathName))
			{
				string text = null;
				string text2;
				while ((text2 = streamReader.ReadLine()) != null)
				{
					clsOperationGroup clsOperationGroup = null;
					parsSN(text2);
					if (NCUpdater.IsFanuc)
					{
						Match match = new Regex("^(N\\d+)\\s*\\(\\s*T").Match(text2.Trim());
						if (match.Success)
						{
							text = match.Groups[1].Value;
							clsOperationGroup = new clsOperationGroup();
							addGroupInfo(text2, clsOperationGroup);
							dicOperationGroup.Add(text, clsOperationGroup);
							continue;
						}
						string str = "G441";
						if (IniControl.dicSectionConfig.ContainsKey("Output") && IniControl.dicSectionConfig["Output"].ContainsKey("Fanuc_FeatureCoordinateName"))
						{
							str = IniControl.dicSectionConfig["Output"]["Fanuc_FeatureCoordinateName"];
						}
						string arg = Regex.Escape(str);
						Match match2 = new Regex($"^{arg}\\s*.*?\\(\\s*([^)]+)\\s*\\)$", RegexOptions.IgnoreCase).Match(text2.Trim());
						if (!match2.Success)
						{
							continue;
						}
						Feature feature = new Feature();
						feature.ID = match2.Groups[1].Value;
						if (!string.IsNullOrEmpty(text) && dicOperationGroup.ContainsKey(text))
						{
							Match match3 = Regex.Match(text2, "E([-+]?[0-9]*\\.?[0-9]+)");
							if (match3.Success)
							{
								feature.ErrorThreshold = float.Parse(match3.Groups[1].Value);
							}
							dicOperationGroup[text].Features.Add(feature);
						}
						continue;
					}
					Match match4 = new Regex("\\b(PH\\d+):").Match(text2.Trim());
					if (match4.Success)
					{
						string text3 = streamReader.ReadLine();
						if (!string.IsNullOrEmpty(text3) && text3.Trim().StartsWith("MSG", StringComparison.OrdinalIgnoreCase))
						{
							text = match4.Groups[1].Value;
							clsOperationGroup = new clsOperationGroup();
							addGroupInfo(text3, clsOperationGroup);
							dicOperationGroup.Add(text, clsOperationGroup);
							continue;
						}
					}
					string str2 = "P_G441";
					if (IniControl.dicSectionConfig.ContainsKey("Output") && IniControl.dicSectionConfig["Output"].ContainsKey("Siemens_FeatureCoordinateName"))
					{
						str2 = IniControl.dicSectionConfig["Output"]["Siemens_FeatureCoordinateName"];
					}
					Match match5 = new Regex("^" + Regex.Escape(str2) + "\\b.*;\\s*(.+)$", RegexOptions.IgnoreCase).Match(text2.Trim());
					if (match5.Success)
					{
						Feature feature2 = new Feature();
						feature2.ID = match5.Groups[1].Value;
						if (!string.IsNullOrEmpty(text) && dicOperationGroup.ContainsKey(text))
						{
							string[] array = text2.Split(',');
							feature2.ErrorThreshold = float.Parse(array[3]);
							dicOperationGroup[text].Features.Add(feature2);
						}
					}
				}
			}
			using (StreamReader streamReader2 = new StreamReader(openedCoordinateFilePathName))
			{
				string text4 = null;
				string text5;
				while ((text5 = streamReader2.ReadLine()) != null)
				{
					if (NCUpdater.IsFanuc)
					{
						Match match6 = Regex.Match(text5.Trim(), "^N\\d+\\s*\\(\\s*(?!T)(?!.*SPARE OFFSET).*?([A-Za-z])\\s*(-?\\d+)\\)$", RegexOptions.IgnoreCase);
						if (match6.Success)
						{
							string value = match6.Groups[2].Value;
							if ((text5 = streamReader2.ReadLine()) != null)
							{
								Match match7 = Regex.Match(text5, "E([-+]?[0-9]*\\.?[0-9]+)");
								if (match7.Success)
								{
									if (!tmpAngleErrorThreshold.ContainsKey(value))
									{
										tmpAngleErrorThreshold.Add(value, float.Parse(match7.Groups[1].Value));
									}
									else
									{
										tmpAngleErrorThreshold[value] = float.Parse(match7.Groups[1].Value);
									}
								}
							}
						}
						Match match8 = new Regex("^(N\\d+)\\s*\\(\\s*T").Match(text5.Trim());
						if (!match8.Success)
						{
							continue;
						}
						text4 = match8.Groups[1].Value;
						if ((text5 = streamReader2.ReadLine()) != null)
						{
							Match match9 = Regex.Match(text5, "E([-+]?[0-9]*\\.?[0-9]+)");
							if (match9.Success && dicOperationGroup.ContainsKey(text4))
							{
								dicOperationGroup[text4].ErrorThreshold = float.Parse(match9.Groups[1].Value);
							}
						}
						continue;
					}
					string value2 = "P_G541";
					if (IniControl.dicSectionConfig.ContainsKey("Output") && IniControl.dicSectionConfig["Output"].ContainsKey("Siemens_GroupCoordinateName"))
					{
						value2 = IniControl.dicSectionConfig["Output"]["Siemens_GroupCoordinateName"];
					}
					Match match10 = new Regex("\\b(PH\\d+):").Match(text5.Trim());
					if (!match10.Success)
					{
						continue;
					}
					string text6 = streamReader2.ReadLine();
					if (string.IsNullOrEmpty(text6) || !text6.Trim().StartsWith("MSG", StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}
					text4 = match10.Groups[1].Value;
					if (dicOperationGroup.ContainsKey(text4))
					{
						text6 = streamReader2.ReadLine();
						if (!string.IsNullOrEmpty(text6) && text6.StartsWith(value2))
						{
							string[] array2 = text6.Split(',');
							dicOperationGroup[text4].ErrorThreshold = float.Parse(array2[1]);
						}
						continue;
					}
					Match match11 = Regex.Match(text6.Trim(), "^MSG\\s*\\(\\s*\"([^\"]*)\"", RegexOptions.IgnoreCase);
					if (!match11.Success)
					{
						continue;
					}
					string text7 = match11.Groups[1].Value.Trim();
					if (text7.Contains("SPARE OFFSET") || Regex.IsMatch(text7, "^T", RegexOptions.IgnoreCase))
					{
						continue;
					}
					Match match12 = Regex.Match(text7, "([A-Za-z])\\s*(-?\\d+)", RegexOptions.IgnoreCase);
					if (!match12.Success)
					{
						continue;
					}
					string value3 = match12.Groups[2].Value;
					text6 = streamReader2.ReadLine();
					if (!string.IsNullOrEmpty(text6) && text6.StartsWith(value2))
					{
						string[] array3 = text6.Split(',');
						if (!tmpAngleErrorThreshold.ContainsKey(value3))
						{
							tmpAngleErrorThreshold.Add(value3, float.Parse(array3[1]));
						}
						else
						{
							tmpAngleErrorThreshold[value3] = float.Parse(array3[1]);
						}
					}
				}
			}
		}

		public static List<string> TokenizeLine(string line)
		{
			List<string> list = new List<string>();
			if (string.IsNullOrWhiteSpace(line))
			{
				return list;
			}
			line = line.Trim();
			StringBuilder stringBuilder = new StringBuilder();
			for (int i = 0; i < line.Length; i++)
			{
				char c = line[i];
				switch (c)
				{
				case '(':
				{
					if (stringBuilder.Length > 0)
					{
						list.Add(stringBuilder.ToString());
						stringBuilder.Clear();
					}
					int num3 = i;
					int num4 = line.IndexOf(')', num3 + 1);
					if (num4 > num3)
					{
						string item = line.Substring(num3, num4 - num3 + 1);
						list.Add(item);
						i = num4;
					}
					else
					{
						list.Add("(");
					}
					continue;
				}
				case '[':
				{
					int num = i;
					int num2 = line.IndexOf(']', num + 1);
					if (num2 > num)
					{
						string text = line.Substring(num, num2 - num + 1);
						if (stringBuilder.Length > 0 && char.IsLetter(stringBuilder[0]))
						{
							stringBuilder.Append(text);
						}
						else
						{
							list.Add(text);
						}
						i = num2;
					}
					else
					{
						stringBuilder.Append('[');
					}
					continue;
				}
				}
				if (char.IsLetter(c))
				{
					if (stringBuilder.Length > 0)
					{
						list.Add(stringBuilder.ToString());
						stringBuilder.Clear();
					}
					stringBuilder.Append(c);
				}
				else
				{
					stringBuilder.Append(c);
				}
			}
			if (stringBuilder.Length > 0)
			{
				list.Add(stringBuilder.ToString());
			}
			return list;
		}

		public static void FindXYZFromTokens(List<string> tokens, out string strX, out string strY, out string strZ)
		{
			strX = null;
			strY = null;
			strZ = null;
			for (int i = 0; i < tokens.Count; i++)
			{
				string text = tokens[i].Trim();
				if (string.IsNullOrEmpty(text))
				{
					continue;
				}
				if (text.StartsWith("X", StringComparison.OrdinalIgnoreCase))
				{
					if (text.Length > 1)
					{
						strX = text.Substring(1);
					}
					else if (i + 1 < tokens.Count)
					{
						strX = tokens[i + 1];
					}
				}
				else if (text.StartsWith("Y", StringComparison.OrdinalIgnoreCase))
				{
					if (text.Length > 1)
					{
						strY = text.Substring(1);
					}
					else if (i + 1 < tokens.Count)
					{
						strY = tokens[i + 1];
					}
				}
				else if (text.StartsWith("Z", StringComparison.OrdinalIgnoreCase))
				{
					if (text.Length > 1)
					{
						strZ = text.Substring(1);
					}
					else if (i + 1 < tokens.Count)
					{
						strZ = tokens[i + 1];
					}
				}
			}
		}

		public static void CleanAndParseXYZ(string strX, string strY, string strZ, out float x, out float y, out float z)
		{
			x = float.NaN;
			y = float.NaN;
			z = float.NaN;
			x = ParseCleanValue(strX);
			y = ParseCleanValue(strY);
			z = ParseCleanValue(strZ);
		}

		private static float ParseCleanValue(string input)
		{
			if (string.IsNullOrWhiteSpace(input))
			{
				return float.NaN;
			}
			MatchCollection matchCollection = Regex.Matches(Regex.Replace(input.Replace("[", "").Replace("]", ""), "#\\d+", ""), "[-+]?\\d+(\\.\\d+)?");
			if (matchCollection.Count > 0 && float.TryParse(matchCollection[matchCollection.Count - 1].Value, out var result))
			{
				return result;
			}
			return float.NaN;
		}

		private static NcType detectNcType(string line)
		{
			if (string.IsNullOrWhiteSpace(line))
			{
				return NcType.Unknown;
			}
			string input = line.TrimStart();
			if (Regex.IsMatch(input, "^N\\d+"))
			{
				return NcType.Fanuc;
			}
			if (Regex.IsMatch(input, "^PH\\d+:"))
			{
				return NcType.Siemens;
			}
			return NcType.Unknown;
		}

		private static bool IsFileWithFanuc(string filePathName)
		{
			using (IEnumerator<string> enumerator = File.ReadLines(filePathName).GetEnumerator())
			{
				while (enumerator.MoveNext())
				{
					switch (detectNcType(enumerator.Current))
					{
					case NcType.Fanuc:
						return true;
					case NcType.Siemens:
						return false;
					}
				}
			}
			return true;
		}

		private static float getCorrectedResult(float correctedDeviation, float lowerTolerance, float upperTolerance)
		{
			if (correctedDeviation >= lowerTolerance && correctedDeviation <= upperTolerance)
			{
				return 0f;
			}
			if (correctedDeviation < lowerTolerance)
			{
				return correctedDeviation - lowerTolerance;
			}
			return (float)Math.Round(correctedDeviation - upperTolerance, 3);
		}

		private static CorrectedResultFeature addCorrectedResult(clsOperationGroup group, Feature feature, string strName, float translationValueAngle, float translationValueCoordinate, float translationValueFeature, clsCMMData.Measurement measurement)
		{
			CorrectedResultFeature correctedResultFeature = new CorrectedResultFeature();
			bool flag = false;
			bool flag2 = false;
			bool isErrorMeasurementFeature = false;
			string text = ((!string.IsNullOrEmpty(group.AngleA)) ? group.AngleA : group.AngleB);
			if (!string.IsNullOrEmpty(text) && dicAngleGroup.ContainsKey(text))
			{
				foreach (clsRefCMMMeasurementInfo cmmErrorThreshold in dicAngleGroup[text].CmmErrorThresholdList)
				{
					if (measurement == cmmErrorThreshold.Measurement)
					{
						flag = true;
						break;
					}
				}
			}
			if (!flag)
			{
				foreach (clsRefCMMMeasurementInfo cmmErrorThreshold2 in group.CmmErrorThresholdList)
				{
					if (measurement == cmmErrorThreshold2.Measurement)
					{
						flag2 = true;
						break;
					}
				}
			}
			if (!flag2)
			{
				foreach (clsRefCMMMeasurementInfo cmmErrorThreshold3 in feature.CmmErrorThresholdList)
				{
					if (measurement == cmmErrorThreshold3.Measurement)
					{
						isErrorMeasurementFeature = true;
						break;
					}
				}
			}
			if (!clsCommon.IsValidValue(translationValueAngle))
			{
				translationValueAngle = 0f;
			}
			if (!clsCommon.IsValidValue(translationValueCoordinate))
			{
				translationValueCoordinate = 0f;
			}
			if (!clsCommon.IsValidValue(translationValueFeature))
			{
				translationValueFeature = 0f;
			}
			float num = (float)Math.Round(measurement.MeasuredValue + translationValueFeature + translationValueCoordinate + translationValueAngle, 3);
			float num2 = Math.Abs(num - measurement.NominalValue);
			float num3 = ((Math.Abs(num) > Math.Abs(measurement.NominalValue)) ? num2 : ((Math.Abs(num) < Math.Abs(measurement.NominalValue)) ? (0f - num2) : ((num > measurement.NominalValue) ? num2 : ((!(num < measurement.NominalValue)) ? 0f : (0f - num2)))));
			num3 = (float)Math.Round(num3, 3);
			float correctedResult = getCorrectedResult(num3, measurement.LowerToleranceLimit, measurement.UpperToleranceLimit);
			bool correctedResultOK = correctedResult == 0f;
			if (measurement.LowerToleranceLimit == 0f && measurement.UpperToleranceLimit == 0f)
			{
				correctedResultOK = true;
				flag = false;
				flag2 = false;
				isErrorMeasurementFeature = false;
			}
			correctedResultFeature.CMMFeatureID = strName;
			correctedResultFeature.CMMParameterName = measurement.ParameterName;
			correctedResultFeature.CMMMeasuredValue = measurement.MeasuredValue;
			correctedResultFeature.CMMNominalValue = measurement.NominalValue;
			correctedResultFeature.CMMUpperToleranceLimit = measurement.UpperToleranceLimit;
			correctedResultFeature.CMMLowerToleranceLimit = measurement.LowerToleranceLimit;
			correctedResultFeature.CMMDeviation = measurement.Deviation;
			correctedResultFeature.CMMResult = measurement.Result;
			correctedResultFeature.TranslationValueAngle = translationValueAngle;
			correctedResultFeature.TranslationValue1st = translationValueCoordinate;
			correctedResultFeature.TranslationValue2nd = translationValueFeature;
			correctedResultFeature.CorrectedValue = num;
			correctedResultFeature.CorrectedDivation = num3;
			correctedResultFeature.CorrectedResult = correctedResult;
			correctedResultFeature.CorrectedResultOK = correctedResultOK;
			correctedResultFeature.IsErrorMeasurementAngle = flag;
			correctedResultFeature.IsErrorMeasurementCoordinate = flag2;
			correctedResultFeature.IsErrorMeasurementFeature = isErrorMeasurementFeature;
			return correctedResultFeature;
		}

		public static void MakeResultData()
		{
			TotalcomputedCount = 0;
			NGcomputedCount = 0;
			OKsecondMatchingCount = 0;
			ErrorcomputedCount = 0;
			NGcomputedGroupList.Clear();
			foreach (KeyValuePair<string, clsOperationGroup> item in dicOperationGroup)
			{
				clsOperationGroup value = item.Value;
				clsAngleGroup clsAngleGroup = null;
				string key = ((!string.IsNullOrEmpty(value.AngleA)) ? value.AngleA : value.AngleB);
				if (dicAngleGroup.ContainsKey(key))
				{
					clsAngleGroup = dicAngleGroup[key];
				}
				foreach (Feature feature in value.Features)
				{
					feature.CorrectedResultList.Clear();
					if (feature.RefCMMDataFeatureList.Count <= 0)
					{
						continue;
					}
					float num = 0f;
					float num2 = 0f;
					float num3 = 0f;
					int num4 = 0;
					int num5 = 0;
					int num6 = 0;
					if (feature.TranslationCMMXList.Count > 0)
					{
						foreach (float translationCMMX in feature.TranslationCMMXList)
						{
							num += translationCMMX;
						}
						num4 = feature.TranslationCMMXList.Count;
					}
					if (feature.TranslationCMMYList.Count > 0)
					{
						foreach (float translationCMMY in feature.TranslationCMMYList)
						{
							num2 += translationCMMY;
						}
						num5 = feature.TranslationCMMYList.Count;
					}
					if (feature.TranslationCMMZList.Count > 0)
					{
						foreach (float translationCMMZ in feature.TranslationCMMZList)
						{
							num3 += translationCMMZ;
						}
						num6 = feature.TranslationCMMZList.Count;
					}
					if (num4 > 0)
					{
						num /= (float)num4;
					}
					if (num5 > 0)
					{
						num2 /= (float)num5;
					}
					if (num6 > 0)
					{
						num3 /= (float)num6;
					}
					feature.TranslationCMMAvrX = num;
					feature.TranslationCMMAvrY = num2;
					feature.TranslationCMMAvrZ = num3;
					foreach (clsCMMData.Feature refCMMDataFeature in feature.RefCMMDataFeatureList)
					{
						TotalcomputedCount++;
						float translationValueAngle = float.NaN;
						float num7 = float.NaN;
						float num8 = float.NaN;
						foreach (clsCMMData.Measurement measurement in refCMMDataFeature.Measurements)
						{
							switch (measurement.ParameterName.ToUpper())
							{
							case "X":
								if (clsAngleGroup != null)
								{
									translationValueAngle = clsAngleGroup.TranslationCMMX;
								}
								num7 = value.TranslationCMMX;
								num8 = num;
								break;
							case "Y":
								if (clsAngleGroup != null)
								{
									translationValueAngle = clsAngleGroup.TranslationCMMY;
								}
								num7 = value.TranslationCMMY;
								num8 = num2;
								break;
							case "Z":
								if (clsAngleGroup != null)
								{
									translationValueAngle = clsAngleGroup.TranslationCMMZ;
								}
								num7 = value.TranslationCMMZ;
								num8 = num3;
								break;
							default:
								continue;
							}
							CorrectedResultFeature correctedResultFeature = addCorrectedResult(value, feature, refCMMDataFeature.ID, translationValueAngle, num7, num8, measurement);
							bool flag = false;
							if (clsCommon.IsValidValue(correctedResultFeature.TranslationValue2nd) && correctedResultFeature.TranslationValue2nd != 0f)
							{
								flag = true;
							}
							if (!flag && correctedResultFeature.IsErrorMeasurementAngle)
							{
								NGcomputedGroupList.Add(item.Key);
								ErrorcomputedCount++;
							}
							else if (!flag && correctedResultFeature.IsErrorMeasurementCoordinate)
							{
								NGcomputedGroupList.Add(item.Key);
								ErrorcomputedCount++;
							}
							else if (!flag && correctedResultFeature.IsErrorMeasurementFeature)
							{
								NGcomputedGroupList.Add(item.Key);
								ErrorcomputedCount++;
							}
							else if (!correctedResultFeature.CorrectedResultOK)
							{
								NGcomputedGroupList.Add(item.Key);
								NGcomputedCount++;
							}
							feature.CorrectedResultList.Add(correctedResultFeature);
						}
					}
				}
			}
			NCUpdater.Update();
			MeasuredTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
		}

		private static void FilterByErrorThreshold(List<clsRefCMMMeasurementInfo> sourceList, List<clsRefCMMMeasurementInfo> errorList, double errorThreshold)
		{
			for (int num = sourceList.Count - 1; num >= 0; num--)
			{
				clsRefCMMMeasurementInfo clsRefCMMMeasurementInfo2 = sourceList[num];
				float num2 = Math.Abs(clsRefCMMMeasurementInfo2.Measurement.UpperToleranceLimit);
				float num3 = Math.Abs(clsRefCMMMeasurementInfo2.Measurement.Deviation);
				if (num2 <= 0f || (double)(num3 / num2) > errorThreshold)
				{
					clsRefCMMMeasurementInfo2.IsErrorThreshold = true;
					errorList.Add(clsRefCMMMeasurementInfo2);
					sourceList.RemoveAt(num);
				}
			}
		}

		public static List<clsRefCMMMeasurementInfo> SelectCMMListByCorrectRate(List<clsRefCMMMeasurementInfo> cmmList, float correct_rate, ref List<clsRefCMMMeasurementInfo> needUnitXList)
		{
			if (cmmList == null || cmmList.Count == 0)
			{
				return new List<clsRefCMMMeasurementInfo>();
			}
			List<clsRefCMMMeasurementInfo> list = new List<clsRefCMMMeasurementInfo>();
			List<clsRefCMMMeasurementInfo> list2 = new List<clsRefCMMMeasurementInfo>();
			foreach (clsRefCMMMeasurementInfo cmm in cmmList)
			{
				if (cmm.Measurement.Deviation >= 0f)
				{
					list.Add(cmm);
				}
				else
				{
					list2.Add(cmm);
				}
			}
			int count = cmmList.Count;
			float num = (float)list.Count / (float)count;
			float num2 = (float)list2.Count / (float)count;
			bool flag = num > correct_rate;
			bool flag2 = num2 > correct_rate;
			if (flag && flag2)
			{
				if (num >= num2)
				{
					needUnitXList.AddRange(list2);
					return list;
				}
				needUnitXList.AddRange(list);
				return list2;
			}
			if (flag)
			{
				needUnitXList.AddRange(list2);
				return list;
			}
			if (flag2)
			{
				needUnitXList.AddRange(list);
				return list2;
			}
			needUnitXList.AddRange(cmmList);
			return new List<clsRefCMMMeasurementInfo>();
		}

		public static List<clsRefCMMMeasurementInfo> CollectByMinCorrectRate(List<clsRefCMMMeasurementInfo> cmmList, float min_correct_rate)
		{
			List<clsRefCMMMeasurementInfo> list = new List<clsRefCMMMeasurementInfo>();
			if (cmmList == null || cmmList.Count == 0)
			{
				return list;
			}
			foreach (clsRefCMMMeasurementInfo cmm in cmmList)
			{
				float deviation = cmm.Measurement.Deviation;
				float num = 0f;
				if (deviation < 0f)
				{
					num = Math.Abs(cmm.Measurement.LowerToleranceLimit);
					if (num <= 0f)
					{
						continue;
					}
				}
				else
				{
					num = Math.Abs(cmm.Measurement.UpperToleranceLimit);
					if (num <= 0f)
					{
						continue;
					}
				}
				if (Math.Abs(deviation) / num >= min_correct_rate)
				{
					list.Add(cmm);
				}
			}
			return list;
		}

		private static void clearComputeTranslationOperationGroup()
		{
			foreach (KeyValuePair<string, clsOperationGroup> item in dicOperationGroup)
			{
				clsOperationGroup value = item.Value;
				value.ClearComputeData();
				foreach (Feature feature in value.Features)
				{
					feature.ClearComputeData();
					feature.IsFeatureCorrection = false;
				}
			}
		}

		private static void clearComputeTranslationItems()
		{
			foreach (KeyValuePair<string, clsAngleGroup> item in dicAngleGroup)
			{
				item.Value.ClearComputeData();
			}
			clearComputeTranslationOperationGroup();
		}

		private static void computeTranslationAngleGroup(List<clsRefCMMMeasurementInfo> cmmList, clsAngleGroup group)
		{
			if (cmmList.Count == 0)
			{
				return;
			}
			bool flag = false;
			float num = 0f;
			if (IniControl.dicSectionConfig.ContainsKey("Option") && IniControl.dicSectionConfig["Option"].ContainsKey("ApplyErrorAngle"))
			{
				flag = bool.Parse(IniControl.dicSectionConfig["Option"]["ApplyErrorAngle"]);
				if (IniControl.dicSectionConfig["Option"].ContainsKey("ErrorAngleThreshold"))
				{
					num = float.Parse(IniControl.dicSectionConfig["Option"]["ErrorAngleThreshold"]) / 100f;
				}
			}
			float num2 = 1f;
			if (IniControl.dicSectionConfig.ContainsKey("Output") && IniControl.dicSectionConfig["Output"].ContainsKey("Rate"))
			{
				num2 = float.Parse(IniControl.dicSectionConfig["Output"]["Rate"]) / 100f;
			}
			if (flag)
			{
				FilterByErrorThreshold(cmmList, group.CmmErrorThresholdList, num);
			}
			else
			{
				FilterByErrorThreshold(cmmList, group.CmmErrorThresholdList, group.ErrorThreshold);
			}
			float num3 = clsCommon.GetBestTranslation(cmmList) * num2;
			if (num3 != 0f)
			{
				switch (cmmList[0].Measurement.ParameterName)
				{
				case "X":
					group.TranslationCMMX = num3;
					break;
				case "Y":
					group.TranslationCMMY = num3;
					break;
				case "Z":
					group.TranslationCMMZ = num3;
					break;
				}
			}
		}

		private static void computeTranslationOperationGroup(List<clsRefCMMMeasurementInfo> cmmList, clsOperationGroup group)
		{
			if (cmmList == null || cmmList.Count == 0)
			{
				return;
			}
			string text = ((!string.IsNullOrEmpty(group.AngleA)) ? group.AngleA : group.AngleB);
			float num = 0f;
			float num2 = 0f;
			float num3 = 0f;
			if (!string.IsNullOrEmpty(text) && dicAngleGroup.ContainsKey(text))
			{
				if (clsCommon.IsValidValue(dicAngleGroup[text].TranslationCMMX))
				{
					num = dicAngleGroup[text].TranslationCMMX;
				}
				if (clsCommon.IsValidValue(dicAngleGroup[text].TranslationCMMY))
				{
					num2 = dicAngleGroup[text].TranslationCMMY;
				}
				if (clsCommon.IsValidValue(dicAngleGroup[text].TranslationCMMZ))
				{
					num3 = dicAngleGroup[text].TranslationCMMZ;
				}
			}
			float correct_rate = 0f;
			if (IniControl.dicSectionConfig.ContainsKey("Option") && IniControl.dicSectionConfig["Option"].ContainsKey("CoordinateThreshold"))
			{
				correct_rate = float.Parse(IniControl.dicSectionConfig["Option"]["CoordinateThreshold"]) / 100f;
			}
			float min_correct_rate = 0f;
			if (IniControl.dicSectionConfig.ContainsKey("Option") && IniControl.dicSectionConfig["Option"].ContainsKey("MinTolerance"))
			{
				min_correct_rate = float.Parse(IniControl.dicSectionConfig["Option"]["MinTolerance"]) / 100f;
			}
			float num4 = 1f;
			if (IniControl.dicSectionConfig.ContainsKey("Output") && IniControl.dicSectionConfig["Output"].ContainsKey("Rate"))
			{
				num4 = float.Parse(IniControl.dicSectionConfig["Output"]["Rate"]) / 100f;
			}
			bool flag = false;
			float num5 = 0f;
			if (IniControl.dicSectionConfig.ContainsKey("Option") && IniControl.dicSectionConfig["Option"].ContainsKey("ApplyErrorCoordinate"))
			{
				flag = bool.Parse(IniControl.dicSectionConfig["Option"]["ApplyErrorCoordinate"]);
				if (IniControl.dicSectionConfig["Option"].ContainsKey("ErrorCoordinateThreshold"))
				{
					num5 = float.Parse(IniControl.dicSectionConfig["Option"]["ErrorCoordinateThreshold"]) / 100f;
				}
			}
			if (flag)
			{
				FilterByErrorThreshold(cmmList, group.CmmErrorThresholdList, num5);
			}
			else
			{
				FilterByErrorThreshold(cmmList, group.CmmErrorThresholdList, group.ErrorThreshold);
			}
			List<clsRefCMMMeasurementInfo> needUnitXList = new List<clsRefCMMMeasurementInfo>();
			List<clsRefCMMMeasurementInfo> list = CollectByMinCorrectRate(SelectCMMListByCorrectRate(cmmList, correct_rate, ref needUnitXList), min_correct_rate);
			float num6 = clsCommon.GetBestTranslation(list) * num4;
			if (num6 != 0f && list.Count > 0)
			{
				switch (list[0].Measurement.ParameterName)
				{
				case "X":
					num6 = (group.TranslationCMMX = num6 - num);
					break;
				case "Y":
					num6 = (group.TranslationCMMY = num6 - num2);
					break;
				case "Z":
					num6 = (group.TranslationCMMZ = num6 - num3);
					break;
				}
			}
		}

		public static void ComputeTranslationFeature()
		{
			float num = 1f;
			if (IniControl.dicSectionConfig.ContainsKey("Output") && IniControl.dicSectionConfig["Output"].ContainsKey("Rate"))
			{
				num = float.Parse(IniControl.dicSectionConfig["Output"]["Rate"]) / 100f;
			}
			bool flag = false;
			float num2 = 0f;
			if (IniControl.dicSectionConfig.ContainsKey("Option") && IniControl.dicSectionConfig["Option"].ContainsKey("ApplyErrorFeature"))
			{
				flag = bool.Parse(IniControl.dicSectionConfig["Option"]["ApplyErrorFeature"]);
				if (IniControl.dicSectionConfig["Option"].ContainsKey("ErrorFeatureThreshold"))
				{
					num2 = float.Parse(IniControl.dicSectionConfig["Option"]["ErrorFeatureThreshold"]) / 100f;
				}
			}
			foreach (KeyValuePair<string, clsOperationGroup> item4 in dicOperationGroup)
			{
				clsOperationGroup value = item4.Value;
				clsAngleGroup clsAngleGroup = null;
				string key = ((!string.IsNullOrEmpty(value.AngleA)) ? value.AngleA : value.AngleB);
				if (dicAngleGroup.ContainsKey(key))
				{
					clsAngleGroup = dicAngleGroup[key];
				}
				foreach (Feature feature in value.Features)
				{
					feature.ClearComputeData();
					if (!feature.IsFeatureCorrection)
					{
						continue;
					}
					foreach (clsCMMData.Feature refCMMDataFeature in feature.RefCMMDataFeatureList)
					{
						foreach (clsCMMData.Measurement measurement in refCMMDataFeature.Measurements)
						{
							if (!(measurement.ParameterName != "X") || !(measurement.ParameterName != "Y") || !(measurement.ParameterName != "Z"))
							{
								float value2 = 0f;
								switch (measurement.ParameterName)
								{
								case "X":
								{
									float num7 = (clsCommon.IsValidValue(clsAngleGroup.TranslationCMMX) ? clsAngleGroup.TranslationCMMX : 0f);
									float num8 = (clsCommon.IsValidValue(value.TranslationCMMX) ? value.TranslationCMMX : 0f);
									float item3 = (measurement.NominalValue - (measurement.MeasuredValue + num7 + num8)) * num;
									feature.TranslationCMMXList.Add(item3);
									break;
								}
								case "Y":
								{
									float num5 = (clsCommon.IsValidValue(clsAngleGroup.TranslationCMMY) ? clsAngleGroup.TranslationCMMY : 0f);
									float num6 = (clsCommon.IsValidValue(value.TranslationCMMY) ? value.TranslationCMMY : 0f);
									float item2 = (measurement.NominalValue - (measurement.MeasuredValue + num5 + num6)) * num;
									feature.TranslationCMMYList.Add(item2);
									break;
								}
								case "Z":
								{
									float num3 = (clsCommon.IsValidValue(clsAngleGroup.TranslationCMMZ) ? clsAngleGroup.TranslationCMMZ : 0f);
									float num4 = (clsCommon.IsValidValue(value.TranslationCMMZ) ? value.TranslationCMMZ : 0f);
									float item = (measurement.NominalValue - (measurement.MeasuredValue + num3 + num4)) * num;
									feature.TranslationCMMZList.Add(item);
									break;
								}
								}
								float num9 = feature.ErrorThreshold;
								if (flag)
								{
									num9 = num2;
								}
								float num10 = Math.Abs(measurement.UpperToleranceLimit);
								float num11 = Math.Abs(value2);
								if (num10 <= 0f || num11 / num10 > num9)
								{
									clsRefCMMMeasurementInfo clsRefCMMMeasurementInfo2 = new clsRefCMMMeasurementInfo();
									clsRefCMMMeasurementInfo2.IsErrorThreshold = true;
									feature.CmmErrorThresholdList.Add(clsRefCMMMeasurementInfo2);
								}
							}
						}
					}
				}
			}
			MakeResultData();
		}

		public static void ComputeMatchDataAngleGroup()
		{
			clearComputeTranslationItems();
			foreach (KeyValuePair<string, clsAngleGroup> item in dicAngleGroup)
			{
				List<clsRefCMMMeasurementInfo> list = new List<clsRefCMMMeasurementInfo>();
				List<clsRefCMMMeasurementInfo> list2 = new List<clsRefCMMMeasurementInfo>();
				List<clsRefCMMMeasurementInfo> list3 = new List<clsRefCMMMeasurementInfo>();
				clsAngleGroup value = item.Value;
				foreach (clsAngleGroup.OperationItem operationKey in value.OperationKeyList)
				{
					if (!operationKey.CalcInAngle)
					{
						continue;
					}
					foreach (KeyValuePair<string, clsOperationGroup> item2 in dicOperationGroup)
					{
						if (!(operationKey.OpName == item2.Key))
						{
							continue;
						}
						foreach (Feature feature in item2.Value.Features)
						{
							foreach (clsCMMData.Feature refCMMDataFeature in feature.RefCMMDataFeatureList)
							{
								foreach (clsCMMData.Measurement measurement in refCMMDataFeature.Measurements)
								{
									clsRefCMMMeasurementInfo clsRefCMMMeasurementInfo2 = new clsRefCMMMeasurementInfo();
									clsRefCMMMeasurementInfo2.FeatureID = feature.ID;
									clsRefCMMMeasurementInfo2.Measurement = measurement;
									if (measurement.ParameterName == "X")
									{
										list.Add(clsRefCMMMeasurementInfo2);
									}
									else if (measurement.ParameterName == "Y")
									{
										list2.Add(clsRefCMMMeasurementInfo2);
									}
									else if (measurement.ParameterName == "Z")
									{
										list3.Add(clsRefCMMMeasurementInfo2);
									}
								}
							}
						}
						break;
					}
				}
				computeTranslationAngleGroup(list, value);
				computeTranslationAngleGroup(list2, value);
				computeTranslationAngleGroup(list3, value);
			}
			MakeResultData();
			updateCheckedCalcOperaton();
		}

		private static void updateCheckedCalcOperaton()
		{
			foreach (KeyValuePair<string, clsAngleGroup> item in dicAngleGroup)
			{
				foreach (clsAngleGroup.OperationItem operationKey in item.Value.OperationKeyList)
				{
					clsOperationGroup clsOperationGroup = dicOperationGroup[operationKey.OpName];
					bool flag = false;
					foreach (Feature feature in clsOperationGroup.Features)
					{
						foreach (CorrectedResultFeature correctedResult in feature.CorrectedResultList)
						{
							if (correctedResult.IsErrorMeasurementAngle || correctedResult.IsErrorMeasurementCoordinate || correctedResult.IsErrorMeasurementFeature || !correctedResult.CorrectedResultOK)
							{
								flag = true;
								break;
							}
						}
						if (flag)
						{
							break;
						}
					}
					operationKey.CalcInOperation = flag;
				}
			}
		}

		public static void ComputeMatchDataOperationGroup()
		{
			clearComputeTranslationOperationGroup();
			foreach (KeyValuePair<string, clsOperationGroup> item in dicOperationGroup)
			{
				clsOperationGroup value = item.Value;
				string text = ((!string.IsNullOrEmpty(value.AngleA)) ? value.AngleA : value.AngleB);
				if (!string.IsNullOrEmpty(text) && dicAngleGroup.ContainsKey(text) && !dicAngleGroup[text].IsCalcInOperation(item.Key))
				{
					continue;
				}
				List<clsRefCMMMeasurementInfo> list = new List<clsRefCMMMeasurementInfo>();
				List<clsRefCMMMeasurementInfo> list2 = new List<clsRefCMMMeasurementInfo>();
				List<clsRefCMMMeasurementInfo> list3 = new List<clsRefCMMMeasurementInfo>();
				foreach (Feature feature in value.Features)
				{
					foreach (clsCMMData.Feature refCMMDataFeature in feature.RefCMMDataFeatureList)
					{
						foreach (clsCMMData.Measurement measurement in refCMMDataFeature.Measurements)
						{
							clsRefCMMMeasurementInfo clsRefCMMMeasurementInfo2 = new clsRefCMMMeasurementInfo();
							clsRefCMMMeasurementInfo2.FeatureID = feature.ID;
							clsRefCMMMeasurementInfo2.Measurement = measurement;
							if (measurement.ParameterName == "X")
							{
								list.Add(clsRefCMMMeasurementInfo2);
							}
							else if (measurement.ParameterName == "Y")
							{
								list2.Add(clsRefCMMMeasurementInfo2);
							}
							else if (measurement.ParameterName == "Z")
							{
								list3.Add(clsRefCMMMeasurementInfo2);
							}
						}
					}
				}
				computeTranslationOperationGroup(list, value);
				computeTranslationOperationGroup(list2, value);
				computeTranslationOperationGroup(list3, value);
			}
			applyPriorityOperation();
			MakeResultData();
		}

		private static void applyPriorityOperation()
		{
			foreach (KeyValuePair<string, clsOperationGroup> item in dicOperationGroup)
			{
				clsOperationGroup value = item.Value;
				string text = ((!string.IsNullOrEmpty(value.AngleA)) ? value.AngleA : value.AngleB);
				if (string.IsNullOrEmpty(text) || !dicHoleChart.ContainsKey(text))
				{
					continue;
				}
				foreach (clsHoleChart item2 in dicHoleChart[text])
				{
					if (!string.IsNullOrEmpty(item2.TopPriorityTool) && item2.ToolList.Contains(value.GroupCuttingNo) && value.GroupCuttingNo != item2.TopPriorityTool)
					{
						replaceTranslationCoordAsPriority(item2.TopPriorityTool, value);
					}
				}
			}
		}

		private static void replaceTranslationCoordAsPriority(string topPriorityTool, clsOperationGroup targetGroup)
		{
			foreach (KeyValuePair<string, clsOperationGroup> item in dicOperationGroup)
			{
				clsOperationGroup value = item.Value;
				if (value.GroupCuttingNo == topPriorityTool)
				{
					if (clsCommon.IsValidValue(value.TranslationCMMX))
					{
						targetGroup.TranslationCMMX = value.TranslationCMMX;
					}
					if (clsCommon.IsValidValue(value.TranslationCMMY))
					{
						targetGroup.TranslationCMMY = value.TranslationCMMY;
					}
					if (clsCommon.IsValidValue(value.TranslationCMMZ))
					{
						targetGroup.TranslationCMMZ = value.TranslationCMMZ;
					}
					break;
				}
			}
		}

		public static clsOperationGroup FindSrcGroup(List<string> opNameList)
		{
			foreach (string opName in opNameList)
			{
				foreach (KeyValuePair<string, clsOperationGroup> item in dicOperationGroup)
				{
					clsOperationGroup value = item.Value;
					if (!value.GroupCuttingNo.Equals(opName, StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}
					foreach (Feature feature in value.Features)
					{
						if (feature.RefCMMDataFeatureList.Count > 0)
						{
							return value;
						}
					}
				}
			}
			return null;
		}

		public static void ApplyEquivalentOperationList()
		{
			for (int i = 0; i < IniControl.GetEquivalentOperationListCount(); i++)
			{
				List<string> equivalentOperationListByIndex = IniControl.GetEquivalentOperationListByIndex(i);
				if (equivalentOperationListByIndex == null)
				{
					continue;
				}
				clsOperationGroup clsOperationGroup = FindSrcGroup(equivalentOperationListByIndex);
				if (clsOperationGroup == null)
				{
					continue;
				}
				foreach (string item in equivalentOperationListByIndex)
				{
					if (!item.Equals(clsOperationGroup.GroupCuttingNo, StringComparison.OrdinalIgnoreCase))
					{
						ApplyRefInfoGroup(clsOperationGroup, item);
					}
				}
			}
		}

		public static void ApplyRefInfoGroup(clsOperationGroup src_group, string targetOp)
		{
			foreach (KeyValuePair<string, clsOperationGroup> item in dicOperationGroup)
			{
				bool flag = false;
				clsOperationGroup value = item.Value;
				if (targetOp.Equals(value.GroupCuttingNo, StringComparison.OrdinalIgnoreCase))
				{
					flag = true;
					foreach (Feature feature in src_group.Features)
					{
						ApplyRefInfoFeature(feature, value);
					}
				}
				if (flag)
				{
					break;
				}
			}
		}

		public static void ApplyRefInfoFeature(Feature src_Feature, clsOperationGroup target_group)
		{
			foreach (Feature feature in target_group.Features)
			{
				if (feature.ID.Equals(src_Feature.ID, StringComparison.OrdinalIgnoreCase))
				{
					feature.RefCMMDataFeatureList = src_Feature.RefCMMDataFeatureList;
					break;
				}
			}
		}

		public static void MappingNCDataWithCMMData()
		{
			string text = "";
			TotalcomputedCount = 0;
			OrgNGcomputedCount = 0;
			NGcomputedCount = 0;
			OKsecondMatchingCount = 0;
			ErrorcomputedCount = 0;
			NGcomputedGroupList.Clear();
			NCUpdater.ClearUpdateData();
			OutputLog.Write(string.Format(clsLocale.GetString("IDS_MSG_START_MAPPING")));
			foreach (KeyValuePair<string, clsOperationGroup> item in dicOperationGroup)
			{
				string text2 = $"[{item.Key}]\n";
				clsOperationGroup value = item.Value;
				foreach (Feature feature in value.Features)
				{
					text2 += $"\t[{feature.ID}]\n";
					List<clsCMMData.Feature> list = clsCMMData.FindFeature(feature.ID);
					if (list == null || list.Count == 0)
					{
						string key = "MatchingExclude_" + OperationName;
						string key2 = item.Key + "_" + feature.ID;
						bool result = false;
						if (IniControl.dicSectionConfig.ContainsKey(key) && IniControl.dicSectionConfig[key].ContainsKey(key2))
						{
							bool.TryParse(IniControl.dicSectionConfig[key][key2], out result);
						}
						if (!result)
						{
							OutputLog.Write(clsLocale.GetString("IDS_MSG_ERR_MATCHING_ID").Replace("{op}", item.Key).Replace("{id}", feature.ID));
						}
						text2 += $"\t\t[형상 이름이 일치하는 측정 데이터를 찾을 수 없습니다.]\n";
						continue;
					}
					List<clsCMMData.Feature> list2 = new List<clsCMMData.Feature>();
					foreach (clsCMMData.Feature item2 in list)
					{
						if (!string.IsNullOrEmpty(item2.ToolNumbers) && item2.ToolNumbers.Contains(value.GroupCuttingNo))
						{
							list2.Add(item2);
						}
					}
					if (list2.Count == 0)
					{
						OutputLog.Write(clsLocale.GetString("IDS_MSG_ERR_MATCHING_CUTTING_NO").Replace("{op}", item.Key).Replace("{id}", feature.ID)
							.Replace("{cutting_No}", value.GroupCuttingNo));
						text2 += $"\t\t[툴 번호({value.GroupCuttingNo})가 일치하는 측정 데이터를 찾을 수 없습니다.]\n";
						continue;
					}
					foreach (clsCMMData.Feature item3 in list2)
					{
						int keyByFeature = clsCMMData.GetKeyByFeature(item3);
						if (item3.Type == clsCMMData.FEATURE_TYPE.Hole)
						{
							if (IsEqualDiameter(value.Diameter, item3))
							{
								feature.RefCMMDataFeatureList.Add(item3);
								text2 += string.Format("\t\t{3} : <▶{0}, {1}, {2}>\n", item3.ID, item3.ToolNumbers, item3.Description, keyByFeature);
							}
							else
							{
								text2 += string.Format("\t\t{2} : [공정 직경({0}) 과 측정 데이터 직경({1})이 불일치(제외)]\n", value.Diameter, item3.GetDiameter(), keyByFeature);
							}
						}
						else
						{
							feature.RefCMMDataFeatureList.Add(item3);
							text2 += string.Format("\t\t{3} : <▶{0}, {1}, {2}>\n", item3.ID, item3.ToolNumbers, item3.Description, keyByFeature);
						}
					}
					if (feature.RefCMMDataFeatureList.Count == 0)
					{
						OutputLog.Write(clsLocale.GetString("IDS_MSG_ERR_MATCHING_DIAMETER").Replace("{op}", item.Key).Replace("{id}", feature.ID));
						text2 += string.Format("\t\t[직경이 일치하는 측정 데이터를 찾을 수 없습니다.]\n", value.GroupCuttingNo);
						continue;
					}
					foreach (clsCMMData.Feature refCMMDataFeature in feature.RefCMMDataFeatureList)
					{
						TotalcomputedCount++;
						foreach (clsCMMData.Measurement measurement in refCMMDataFeature.Measurements)
						{
							switch (measurement.ParameterName.ToUpper())
							{
							case "X":
							case "Y":
							case "Z":
							{
								if (float.TryParse(measurement.Result, NumberStyles.Float, CultureInfo.InvariantCulture, out var result2) && result2 != 0f)
								{
									OrgNGcomputedCount++;
									refCMMDataFeature.IsInitialDefect = true;
								}
								break;
							}
							}
						}
					}
				}
				text += text2;
			}
			OutputLog.Write(clsLocale.GetString("IDS_MSG_END_MAPPING"));
			OutputLog.WriteToFile(text, "MatchingResult");
			ApplyEquivalentOperationList();
		}

		public static bool IsEqualDiameter(string ncDiameter, clsCMMData.Feature featureCMMData)
		{
			return clsCommon.IsEqualDiameter(ncDiameter, featureCMMData.GetDiameter());
		}
	}
}
