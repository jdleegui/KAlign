using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace HDIA
{
	public static class NCUpdater
	{
		public static string CoordinateNCFile;

		public static Encoding EncodingCoordinateNCFile;

		public static string[] OrgCoordinateNCLines;

		public static string[] ModifiedCoordinateNCLines;

		public static List<int> ModifiedCoordinateNCLineIndex;

		public static string FeatureNCFile;

		public static Encoding EncodingFeatureNCFile;

		public static string[] OrgFeatureNCLines;

		public static string[] ModifiedFeatureNCLines;

		public static List<int> ModifiedFeatureNCLineIndex;

		public static bool CPCodeOK;

		public static bool OperationOK;

		public static bool IsFanuc { get; set; }

		public static bool IsClickedFinalSendButton { get; set; }

		public static string LastSaveCoordinateFilePathName { get; set; }

		public static string LastSaveFeatureFilePathName { get; set; }

		public static string SavedCMMFilePathName { get; set; }

		public static string OldCoordinateFileSirialNumber { get; set; }

		public static string OldFeatureFileSirialNumber { get; set; }

		public static string NewCoordinateFileSirialNumber { get; set; }

		public static string NewFeatureFileSirialNumber { get; set; }

		public static string OldCMMFileSirialNumber { get; set; }

		public static bool IsInitialSirialNumber { get; set; }

		static NCUpdater()
		{
			CoordinateNCFile = "";
			EncodingCoordinateNCFile = Encoding.Default;
			ModifiedCoordinateNCLineIndex = new List<int>();
			FeatureNCFile = "";
			EncodingFeatureNCFile = Encoding.Default;
			ModifiedFeatureNCLineIndex = new List<int>();
			CPCodeOK = false;
			OperationOK = false;
			IsClickedFinalSendButton = false;
		}

		public static void Update()
		{
			updateCoodinateNCFile(clsNCData.openedCoordinateFilePathName);
		}

		public static void ClearUpdateData()
		{
			CoordinateNCFile = "";
			OrgCoordinateNCLines = new string[0];
			ModifiedCoordinateNCLines = new string[0];
			ModifiedCoordinateNCLineIndex.Clear();
			FeatureNCFile = "";
			OrgFeatureNCLines = new string[0];
			ModifiedFeatureNCLines = new string[0];
			ModifiedFeatureNCLineIndex.Clear();
		}

		private static int updateFeatureNCLines(string[] lines, int nStartLine, string targetGroupID, string targetFeatureID, float newX, float newY, float newZ)
		{
			string value = (IsFanuc ? "N" : "PH");
			bool flag = false;
			string value2 = (IsFanuc ? ("(" + targetFeatureID + ")") : (";" + targetFeatureID));
			for (int i = nStartLine; i < lines.Length; i++)
			{
				string text = lines[i];
				string text2 = text.Trim();
				if (!flag && text2.StartsWith(targetGroupID))
				{
					flag = true;
					continue;
				}
				if (flag && text2.StartsWith(value) && !text2.StartsWith(targetGroupID))
				{
					break;
				}
				if (flag && text.Contains(value2))
				{
					string gLine = text;
					gLine = ((!IsFanuc) ? replaceCoordPH(bCoordinate: false, gLine, targetGroupID, targetFeatureID, newX, newY, newZ) : replaceCoordN(gLine, targetGroupID, targetFeatureID, newX, newY, newZ));
					if (text != gLine)
					{
						lines[i] = gLine;
						ModifiedFeatureNCLineIndex.Add(i);
						return i + 1;
					}
				}
			}
			return 0;
		}

		private static int updateCoodinateNCLines(string[] lines, int nStartLine, string targetID, float newX, float newY, float newZ)
		{
			for (int i = nStartLine; i < lines.Length; i++)
			{
				if (!lines[i].Trim().StartsWith(targetID))
				{
					continue;
				}
				if (targetID.Contains("PH"))
				{
					string value = "P_G541";
					if (IniControl.dicSectionConfig.ContainsKey("Output") && IniControl.dicSectionConfig["Output"].ContainsKey("Siemens_GroupCoordinateName"))
					{
						value = IniControl.dicSectionConfig["Output"]["Siemens_GroupCoordinateName"];
					}
					if (i + 2 < lines.Length && lines[i + 2].Trim().StartsWith(value))
					{
						string gLine = lines[i + 2];
						gLine = replaceCoordPH(bCoordinate: true, gLine, targetID, "", newX, newY, newZ);
						if (lines[i + 2].CompareTo(gLine) == 0)
						{
							return 0;
						}
						lines[i + 2] = gLine;
						ModifiedCoordinateNCLineIndex.Add(i + 2);
						return i + 2;
					}
					continue;
				}
				string value2 = "G541";
				if (IniControl.dicSectionConfig.ContainsKey("Output") && IniControl.dicSectionConfig["Output"].ContainsKey("Fanuc_GroupCoordinateName"))
				{
					value2 = IniControl.dicSectionConfig["Output"]["Fanuc_GroupCoordinateName"];
				}
				if (i + 1 < lines.Length && lines[i + 1].Trim().StartsWith(value2))
				{
					string gLine2 = lines[i + 1];
					gLine2 = replaceCoordN(gLine2, targetID, "", newX, newY, newZ);
					if (lines[i + 1].CompareTo(gLine2) == 0)
					{
						return 0;
					}
					lines[i + 1] = gLine2;
					ModifiedCoordinateNCLineIndex.Add(i + 1);
					return i + 1;
				}
			}
			return 0;
		}

		private static string getNewCoord(string original, float newValue)
		{
			if (float.IsNaN(newValue) || Math.Abs(newValue) < 1E-06f)
			{
				return original;
			}
			int count = original.Length - original.TrimStart(' ').Length;
			int count2 = original.Length - original.TrimEnd(' ').Length;
			string text = clsCommon.FormatValue(float.Parse(original.Trim()) + newValue);
			return new string(' ', count) + text + new string(' ', count2);
		}

		private static string replaceCoordPH(bool bCoordinate, string gLine, string groupID, string FeatureID, float newX, float newY, float newZ)
		{
			string[] array = gLine.Split(',');
			int num = (bCoordinate ? 4 : 6);
			array[num] = getNewCoord(array[num], newX);
			array[num + 1] = getNewCoord(array[num + 1], newY);
			string text = array[num + 2];
			int num2 = text.LastIndexOf(')');
			if (num2 >= 0)
			{
				string text2 = text.Substring(num2);
				string original = text.Substring(0, num2);
				array[num + 2] = getNewCoord(original, newZ) + text2;
			}
			else
			{
				array[num + 2] = getNewCoord(text, newZ);
			}
			return string.Join(",", array);
		}

		private static string replaceCoordN(string gLine, string groupID, string FeatureID, float newX, float newY, float newZ)
		{
			if (!float.IsNaN(newX) || Math.Abs(newX) < 1E-06f)
			{
				Match match = new Regex("X([-+]?[0-9]*\\.?[0-9]+)").Match(gLine);
				if (match.Success)
				{
					float num = float.Parse(match.Groups[1].Value);
					newX += num;
					gLine = Regex.Replace(gLine, "X[-+]?[0-9]*\\.?[0-9]+", "X" + clsCommon.FormatValue(newX));
				}
			}
			if (!float.IsNaN(newY) || Math.Abs(newY) < 1E-06f)
			{
				Match match2 = new Regex("Y([-+]?[0-9]*\\.?[0-9]+)").Match(gLine);
				if (match2.Success)
				{
					float num2 = float.Parse(match2.Groups[1].Value);
					newY += num2;
					gLine = Regex.Replace(gLine, "Y[-+]?[0-9]*\\.?[0-9]+", "Y" + clsCommon.FormatValue(newY));
				}
			}
			if (!float.IsNaN(newZ) || Math.Abs(newZ) < 1E-06f)
			{
				Match match3 = new Regex("Z([-+]?[0-9]*\\.?[0-9]+)").Match(gLine);
				if (match3.Success)
				{
					float num3 = float.Parse(match3.Groups[1].Value);
					newZ += num3;
					gLine = Regex.Replace(gLine, "Z[-+]?[0-9]*\\.?[0-9]+", "Z" + clsCommon.FormatValue(newZ));
				}
			}
			return gLine;
		}

		private static void getFeatureTranslationCoord(clsNCData.clsOperationGroup group, clsNCData.Feature feature, ref float newX, ref float newY, ref float newZ)
		{
			if (feature.CorrectedResultList.Count < 1 || feature.RefCMMDataFeatureList.Count < 1)
			{
				return;
			}
			foreach (clsNCData.CorrectedResultFeature correctedResult in feature.CorrectedResultList)
			{
				float num = correctedResult.TranslationValue2nd;
				if (!clsCommon.IsValidValue(num))
				{
					continue;
				}
				switch (correctedResult.CMMParameterName)
				{
				case "X":
					if (group.IsTranslationInvertSignX)
					{
						num = 0f - num;
					}
					if (group.AixsTranslationCMMXToNC == Axis.eX)
					{
						newX = num;
					}
					else if (group.AixsTranslationCMMXToNC == Axis.eMinusX)
					{
						newX = 0f - num;
					}
					else if (group.AixsTranslationCMMXToNC == Axis.eY)
					{
						newY = num;
					}
					else if (group.AixsTranslationCMMXToNC == Axis.eMinusY)
					{
						newY = 0f - num;
					}
					else if (group.AixsTranslationCMMXToNC == Axis.eZ)
					{
						newZ = num;
					}
					else if (group.AixsTranslationCMMXToNC == Axis.eMinusZ)
					{
						newZ = 0f - num;
					}
					break;
				case "Y":
					if (group.IsTranslationInvertSignY)
					{
						num = 0f - num;
					}
					if (group.AixsTranslationCMMYToNC == Axis.eX)
					{
						newX = num;
					}
					else if (group.AixsTranslationCMMYToNC == Axis.eMinusX)
					{
						newX = 0f - num;
					}
					else if (group.AixsTranslationCMMYToNC == Axis.eY)
					{
						newY = num;
					}
					else if (group.AixsTranslationCMMYToNC == Axis.eMinusY)
					{
						newY = 0f - num;
					}
					else if (group.AixsTranslationCMMYToNC == Axis.eZ)
					{
						newZ = num;
					}
					else if (group.AixsTranslationCMMYToNC == Axis.eMinusZ)
					{
						newZ = 0f - num;
					}
					break;
				case "Z":
					if (group.IsTranslationInvertSignZ)
					{
						num = 0f - num;
					}
					if (group.AixsTranslationCMMZToNC == Axis.eX)
					{
						newX = num;
					}
					else if (group.AixsTranslationCMMZToNC == Axis.eMinusX)
					{
						newX = 0f - num;
					}
					else if (group.AixsTranslationCMMZToNC == Axis.eY)
					{
						newY = num;
					}
					else if (group.AixsTranslationCMMZToNC == Axis.eMinusY)
					{
						newY = 0f - num;
					}
					else if (group.AixsTranslationCMMZToNC == Axis.eZ)
					{
						newZ = num;
					}
					else if (group.AixsTranslationCMMZToNC == Axis.eMinusZ)
					{
						newZ = 0f - num;
					}
					break;
				}
			}
		}

		private static void updateFeatureNCFile(string path, bool bClearData = true)
		{
			if (!File.Exists(path))
			{
				OutputLog.Write(path + " " + clsLocale.GetString("IDS_NCUPDATER_FILE_NOT_FOUND"));
				return;
			}
			if (bClearData)
			{
				clearNCFileData();
			}
			string text = Path.Combine(Path.GetDirectoryName(path), "Result");
			Directory.CreateDirectory(text);
			FeatureNCFile = Path.Combine(text, Path.GetFileName(path));
			EncodingFeatureNCFile = clsCommon.DetectEncoding(path);
			OrgFeatureNCLines = File.ReadAllLines(path, EncodingFeatureNCFile);
			ModifiedFeatureNCLines = (string[])OrgFeatureNCLines.Clone();
			ModifiedFeatureNCLineIndex.Clear();
			updateSirialNumber(bCoordinate: false);
			foreach (KeyValuePair<string, clsNCData.clsOperationGroup> item in clsNCData.dicOperationGroup)
			{
				clsNCData.clsOperationGroup value = item.Value;
				foreach (clsNCData.Feature feature in value.Features)
				{
					if (feature.CorrectedResultList.Count >= 1 && feature.RefCMMDataFeatureList.Count >= 1 && feature.IsSave)
					{
						float newX = float.NaN;
						float newY = float.NaN;
						float newZ = float.NaN;
						getFeatureTranslationCoord(value, feature, ref newX, ref newY, ref newZ);
						if (clsCommon.IsValidValue(newX) || clsCommon.IsValidValue(newY) || clsCommon.IsValidValue(newZ))
						{
							updateFeatureNCLines(ModifiedFeatureNCLines, 0, item.Key, feature.ID, newX, newY, newZ);
						}
					}
				}
			}
		}

		private static void clearNCFileData()
		{
			OrgCoordinateNCLines = Array.Empty<string>();
			ModifiedCoordinateNCLines = Array.Empty<string>();
			ModifiedCoordinateNCLineIndex.Clear();
			OrgFeatureNCLines = Array.Empty<string>();
			ModifiedFeatureNCLines = Array.Empty<string>();
			ModifiedFeatureNCLineIndex.Clear();
		}

		private static void replaceSN(string[] ModifiedNCLines, List<int> ModifiedNCLineIndex, string new_string)
		{
			Regex regex = new Regex("\\(SN=(?<sn>[A-Za-z0-9]+)\\)");
			for (int i = 0; i < ModifiedNCLines.Length; i++)
			{
				string text = ModifiedNCLines[i];
				if (!string.IsNullOrEmpty(text) && regex.IsMatch(text))
				{
					ModifiedNCLines[i] = regex.Replace(text, (Match m) => "(SN=" + new_string + ")");
					ModifiedNCLineIndex.Add(i);
				}
			}
		}

		private static void updateSirialNumber(bool bCoordinate = true)
		{
			if (bCoordinate)
			{
				if (ModifiedCoordinateNCLines == null || ModifiedCoordinateNCLines.Length < 1)
				{
					OutputLog.Write(clsLocale.GetString("IDS_NCUPDATER_MSG_FAIL_COORD_SN"));
				}
				else
				{
					replaceSN(ModifiedCoordinateNCLines, ModifiedCoordinateNCLineIndex, NewCoordinateFileSirialNumber);
				}
			}
			else if (ModifiedFeatureNCLines == null || ModifiedFeatureNCLines.Length < 1)
			{
				OutputLog.Write(clsLocale.GetString("IDS_NCUPDATER_MSG_FAIL_FEATURE_SN"));
			}
			else
			{
				replaceSN(ModifiedFeatureNCLines, ModifiedFeatureNCLineIndex, NewFeatureFileSirialNumber);
			}
		}

		private static int updateAngleNCFile()
		{
			int num = 0;
			if (OrgCoordinateNCLines == null || OrgCoordinateNCLines.Length < 1)
			{
				OutputLog.Write(clsLocale.GetString("IDS_NCUPDATER_MSG_FAIL_COORD_ANGLE"));
				return 0;
			}
			string text = (IsFanuc ? "N" : "PH");
			string text2 = (IsFanuc ? "N" : "PH");
			if (IniControl.dicSectionConfig.ContainsKey("Output"))
			{
				if (IniControl.dicSectionConfig["Output"].ContainsKey("AngleWriteStart"))
				{
					text += IniControl.dicSectionConfig["Output"]["AngleWriteStart"];
				}
				if (IniControl.dicSectionConfig["Output"].ContainsKey("AngleWriteEnd"))
				{
					text2 += IniControl.dicSectionConfig["Output"]["AngleWriteStart"];
				}
			}
			foreach (KeyValuePair<string, clsNCData.clsAngleGroup> item in clsNCData.dicAngleGroup)
			{
				clsNCData.clsAngleGroup value = item.Value;
				Axis axis = Axis.None;
				Axis axis2 = Axis.None;
				Axis axis3 = Axis.None;
				bool flag = false;
				bool flag2 = false;
				bool flag3 = false;
				if (value.OperationKeyList.Count > 0)
				{
					axis = clsNCData.dicOperationGroup[value.OperationKeyList[0].OpName].AixsTranslationCMMXToNC;
					axis2 = clsNCData.dicOperationGroup[value.OperationKeyList[0].OpName].AixsTranslationCMMYToNC;
					axis3 = clsNCData.dicOperationGroup[value.OperationKeyList[0].OpName].AixsTranslationCMMZToNC;
					flag = clsNCData.dicOperationGroup[value.OperationKeyList[0].OpName].IsTranslationInvertSignX;
					flag2 = clsNCData.dicOperationGroup[value.OperationKeyList[0].OpName].IsTranslationInvertSignY;
					flag3 = clsNCData.dicOperationGroup[value.OperationKeyList[0].OpName].IsTranslationInvertSignZ;
				}
				float num2 = float.NaN;
				float num3 = float.NaN;
				float num4 = float.NaN;
				if (clsCommon.IsValidValue(value.TranslationCMMX))
				{
					float num5 = value.TranslationCMMX;
					if (flag)
					{
						num5 = 0f - num5;
					}
					switch (axis)
					{
					case Axis.eX:
						num2 = num5;
						break;
					case Axis.eMinusX:
						num2 = 0f - num5;
						break;
					case Axis.eY:
						num3 = num5;
						break;
					case Axis.eMinusY:
						num3 = 0f - num5;
						break;
					case Axis.eZ:
						num4 = num5;
						break;
					case Axis.eMinusZ:
						num4 = 0f - num5;
						break;
					}
				}
				if (clsCommon.IsValidValue(value.TranslationCMMY))
				{
					float num6 = value.TranslationCMMY;
					if (flag2)
					{
						num6 = 0f - num6;
					}
					switch (axis2)
					{
					case Axis.eX:
						num2 = num6;
						break;
					case Axis.eMinusX:
						num2 = 0f - num6;
						break;
					case Axis.eY:
						num3 = num6;
						break;
					case Axis.eMinusY:
						num3 = 0f - num6;
						break;
					case Axis.eZ:
						num4 = num6;
						break;
					case Axis.eMinusZ:
						num4 = 0f - num6;
						break;
					}
				}
				if (clsCommon.IsValidValue(value.TranslationCMMZ))
				{
					float num7 = value.TranslationCMMZ;
					if (flag3)
					{
						num7 = 0f - num7;
					}
					switch (axis3)
					{
					case Axis.eX:
						num2 = num7;
						break;
					case Axis.eMinusX:
						num2 = 0f - num7;
						break;
					case Axis.eY:
						num3 = num7;
						break;
					case Axis.eMinusY:
						num3 = 0f - num7;
						break;
					case Axis.eZ:
						num4 = num7;
						break;
					case Axis.eMinusZ:
						num4 = 0f - num7;
						break;
					}
				}
				if (!string.IsNullOrEmpty(value.BlockName) && (clsCommon.IsValidValue(num2) || clsCommon.IsValidValue(num3) || clsCommon.IsValidValue(num4)))
				{
					num = updateCoodinateNCLines(ModifiedCoordinateNCLines, num, value.BlockName, num2, num3, num4);
				}
			}
			return num;
		}

		private static void updateCoodinateNCFile(string path)
		{
			if (!File.Exists(path))
			{
				OutputLog.Write(path + " " + clsLocale.GetString("IDS_NCUPDATER_FILE_NOT_FOUND"));
			}
			else
			{
				if (clsNCData.IsComputedbyOnlyFeature)
				{
					return;
				}
				clearNCFileData();
				string text = Path.Combine(Path.GetDirectoryName(path), "Result");
				Directory.CreateDirectory(text);
				CoordinateNCFile = Path.Combine(text, Path.GetFileName(path));
				EncodingCoordinateNCFile = clsCommon.DetectEncoding(path);
				OrgCoordinateNCLines = File.ReadAllLines(path, EncodingCoordinateNCFile);
				ModifiedCoordinateNCLines = (string[])OrgCoordinateNCLines.Clone();
				ModifiedCoordinateNCLineIndex.Clear();
				updateSirialNumber();
				int nStartLine = updateAngleNCFile();
				foreach (KeyValuePair<string, clsNCData.clsOperationGroup> item in clsNCData.dicOperationGroup)
				{
					clsNCData.clsOperationGroup value = item.Value;
					if (!value.IsSave)
					{
						continue;
					}
					float num = float.NaN;
					float num2 = float.NaN;
					float num3 = float.NaN;
					if (clsCommon.IsValidValue(value.TranslationCMMX))
					{
						float num4 = value.TranslationCMMX;
						if (value.IsTranslationInvertSignX)
						{
							num4 = 0f - num4;
						}
						if (value.AixsTranslationCMMXToNC == Axis.eX)
						{
							num = num4;
						}
						else if (value.AixsTranslationCMMXToNC == Axis.eMinusX)
						{
							num = 0f - num4;
						}
						else if (value.AixsTranslationCMMXToNC == Axis.eY)
						{
							num2 = num4;
						}
						else if (value.AixsTranslationCMMXToNC == Axis.eMinusY)
						{
							num2 = 0f - num4;
						}
						else if (value.AixsTranslationCMMXToNC == Axis.eZ)
						{
							num3 = num4;
						}
						else if (value.AixsTranslationCMMXToNC == Axis.eMinusZ)
						{
							num3 = 0f - num4;
						}
					}
					if (clsCommon.IsValidValue(value.TranslationCMMY))
					{
						float num5 = value.TranslationCMMY;
						if (value.IsTranslationInvertSignY)
						{
							num5 = 0f - num5;
						}
						if (value.AixsTranslationCMMYToNC == Axis.eX)
						{
							num = num5;
						}
						else if (value.AixsTranslationCMMYToNC == Axis.eMinusX)
						{
							num = 0f - num5;
						}
						else if (value.AixsTranslationCMMYToNC == Axis.eY)
						{
							num2 = num5;
						}
						else if (value.AixsTranslationCMMYToNC == Axis.eMinusY)
						{
							num2 = 0f - num5;
						}
						else if (value.AixsTranslationCMMYToNC == Axis.eZ)
						{
							num3 = num5;
						}
						else if (value.AixsTranslationCMMYToNC == Axis.eMinusZ)
						{
							num3 = 0f - num5;
						}
					}
					if (clsCommon.IsValidValue(value.TranslationCMMZ))
					{
						float num6 = value.TranslationCMMZ;
						if (value.IsTranslationInvertSignZ)
						{
							num6 = 0f - num6;
						}
						if (value.AixsTranslationCMMZToNC == Axis.eX)
						{
							num = num6;
						}
						else if (value.AixsTranslationCMMZToNC == Axis.eMinusX)
						{
							num = 0f - num6;
						}
						else if (value.AixsTranslationCMMZToNC == Axis.eY)
						{
							num2 = num6;
						}
						else if (value.AixsTranslationCMMZToNC == Axis.eMinusY)
						{
							num2 = 0f - num6;
						}
						else if (value.AixsTranslationCMMZToNC == Axis.eZ)
						{
							num3 = num6;
						}
						else if (value.AixsTranslationCMMZToNC == Axis.eMinusZ)
						{
							num3 = 0f - num6;
						}
					}
					if (clsCommon.IsValidValue(num) || clsCommon.IsValidValue(num2) || clsCommon.IsValidValue(num3))
					{
						nStartLine = updateCoodinateNCLines(ModifiedCoordinateNCLines, nStartLine, item.Key, num, num2, num3);
					}
				}
				updateFeatureNCFile(clsNCData.openedFeatureFilePathName, bClearData: false);
			}
		}

		public static void SaveNCFile()
		{
			string text = (IsFanuc ? ".NC" : ".SPF");
			LastSaveCoordinateFilePathName = "";
			LastSaveFeatureFilePathName = "";
			bool flag = false;
			if (!string.IsNullOrEmpty(CoordinateNCFile))
			{
				string text2 = CoordinateNCFile;
				if (!string.Equals(Path.GetExtension(text2), text, StringComparison.OrdinalIgnoreCase))
				{
					text2 += text;
				}
				File.WriteAllText(text2, string.Join(Environment.NewLine, ModifiedCoordinateNCLines) + Environment.NewLine + Environment.NewLine, EncodingCoordinateNCFile);
				flag = true;
				LastSaveCoordinateFilePathName = text2;
				OutputLog.Write(text2 + " " + clsLocale.GetString("IDS_NCUPDATER_FILE_SAVED"));
			}
			if (!string.IsNullOrEmpty(FeatureNCFile))
			{
				string text3 = FeatureNCFile;
				if (!string.Equals(Path.GetExtension(text3), text, StringComparison.OrdinalIgnoreCase))
				{
					text3 += text;
				}
				File.WriteAllText(text3, string.Join(Environment.NewLine, ModifiedFeatureNCLines) + Environment.NewLine + Environment.NewLine, EncodingFeatureNCFile);
				flag = true;
				LastSaveFeatureFilePathName = text3;
				OutputLog.Write(text3 + " " + clsLocale.GetString("IDS_NCUPDATER_FILE_SAVED"));
			}
			if (!flag)
			{
				OutputLog.Write(clsLocale.GetString("IDS_NCUPDATER_SAVE_FILE_NOT_FOUND"));
			}
			else
			{
				clsNCData.IsSaveTranslationFile = true;
			}
		}

		public static bool IsCoordinateFileChanged()
		{
			if (ModifiedCoordinateNCLineIndex.Count > 1)
			{
				return true;
			}
			return false;
		}

		public static bool IsFeatureFileChanged()
		{
			if (ModifiedFeatureNCLineIndex.Count > 1)
			{
				return true;
			}
			return false;
		}
	}
}
