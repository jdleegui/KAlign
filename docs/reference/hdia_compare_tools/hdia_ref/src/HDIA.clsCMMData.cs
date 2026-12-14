using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace HDIA
{
	public static class clsCMMData
	{
		public enum FEATURE_TYPE
		{
			Hole,
			Plane,
			Point,
			Cylinder
		}

		public class Measurement
		{
			public string ParameterName { get; set; }

			public float MeasuredValue { get; set; }

			public float NominalValue { get; set; }

			public float UpperToleranceLimit { get; set; }

			public float LowerToleranceLimit { get; set; }

			public float Deviation { get; set; }

			public string Result { get; set; }

			public Measurement()
			{
				ParameterName = string.Empty;
				MeasuredValue = 0f;
				NominalValue = 0f;
				UpperToleranceLimit = 0f;
				LowerToleranceLimit = 0f;
				Deviation = 0f;
				Result = string.Empty;
			}
		}

		public class Feature
		{
			public FEATURE_TYPE Type { get; set; }

			public string ID { get; set; }

			public string ToolNumbers { get; set; }

			public string Description { get; set; }

			public List<Measurement> Measurements { get; set; }

			public bool IsInitialDefect { get; set; }

			public Feature()
			{
				Type = FEATURE_TYPE.Hole;
				ID = string.Empty;
				Description = string.Empty;
				Measurements = new List<Measurement>();
				IsInitialDefect = false;
			}

			public float GetDiameter()
			{
				foreach (Measurement measurement in Measurements)
				{
					if (measurement.ParameterName.ToUpper() == "D")
					{
						return measurement.NominalValue;
					}
				}
				return float.NaN;
			}
		}

		public static class FixedWidthParser
		{
			public static string[] ParseLine(string line)
			{
				return new string[7]
				{
					GetToken(line, 10, 10),
					GetToken(line, 20, 13),
					GetToken(line, 35, 10),
					GetToken(line, 51, 10),
					GetToken(line, 65, 10),
					GetToken(line, 75, 13),
					GetToken(line, 88, -1)
				};
			}

			private static string GetToken(string line, int start, int length)
			{
				if (string.IsNullOrEmpty(line) || line.Length <= start)
				{
					return string.Empty;
				}
				if (length < 0 || line.Length < start + length)
				{
					return line.Substring(start).Trim();
				}
				return line.Substring(start, length).Trim();
			}
		}

		public static Dictionary<int, Feature> dicFeatures = new Dictionary<int, Feature>();

		public static string opendCMMData = "";

		public static int GetKeyByFeature(Feature targetFeature)
		{
			int result = -1;
			if (dicFeatures == null || targetFeature == null)
			{
				return result;
			}
			foreach (KeyValuePair<int, Feature> dicFeature in dicFeatures)
			{
				if (dicFeature.Value != null && dicFeature.Value == targetFeature)
				{
					return dicFeature.Key;
				}
			}
			return result;
		}

		public static List<Feature> FindFeature(string ID)
		{
			ID = ID.Replace(" ", "");
			List<Feature> list = new List<Feature>();
			Regex regex = new Regex($"^{Regex.Escape(ID)}($|_.*$)", RegexOptions.IgnoreCase);
			foreach (KeyValuePair<int, Feature> dicFeature in dicFeatures)
			{
				Feature value = dicFeature.Value;
				string input = value.ID.Replace(" ", "");
				if (regex.IsMatch(input))
				{
					list.Add(value);
				}
			}
			return list;
		}

		private static void clearDicFeatures()
		{
			foreach (Feature value in dicFeatures.Values)
			{
				value.Measurements.Clear();
			}
			dicFeatures.Clear();
		}

		private static FEATURE_TYPE getFeatureTypeFromLine(string line)
		{
			if (line.Contains(clsLocale.GetString("IDS_TYPE_CYLINDER")))
			{
				return FEATURE_TYPE.Cylinder;
			}
			if (line.Contains(clsLocale.GetString("IDS_TYPE_POINT")))
			{
				return FEATURE_TYPE.Point;
			}
			if (line.Contains(clsLocale.GetString("IDS_TYPE_PLANE")))
			{
				return FEATURE_TYPE.Plane;
			}
			return FEATURE_TYPE.Hole;
		}

		public static void LoadCMMData(string filePathName, string keyMatching = "<▶")
		{
			try
			{
				if (!File.Exists(filePathName))
				{
					OutputLog.Write(clsLocale.GetString("IDS_MSG_FILE_NOT_EXIST") + filePathName);
					return;
				}
				clearDicFeatures();
				opendCMMData = Path.Combine(clsCommon.GetDataPath(), Path.GetFileName(filePathName));
				File.Copy(filePathName, opendCMMData, overwrite: true);
				if (!File.Exists(opendCMMData))
				{
					OutputLog.Write(clsLocale.GetString("IDS_MSG_FAIL_LOAD_CMM_FILE") + filePathName);
					return;
				}
				Encoding encoding = clsCommon.DetectEncoding(opendCMMData);
				using (StreamReader streamReader = new StreamReader(opendCMMData, encoding))
				{
					string empty = string.Empty;
					bool flag = false;
					int num = -1;
					string text = string.Empty;
					while ((empty = streamReader.ReadLine()) != null)
					{
						string[] array = empty.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
						if (array.Length != 0 && int.TryParse(array[0], out var result))
						{
							string pattern = keyMatching + "(.*?)>";
							Match match = Regex.Match(empty, pattern);
							if (match.Success)
							{
								Feature feature = new Feature();
								feature.Type = getFeatureTypeFromLine(array[1]);
								string[] array2 = (from t in match.Groups[1].Value.Trim().Replace("<▶", "").Replace(">", "")
										.Split(',')
									select t.Trim()).ToArray();
								if (array2.Length != 0)
								{
									feature.ID = array2[0];
								}
								if (array2.Length > 1)
								{
									feature.ToolNumbers = array2[1];
								}
								if (array2.Length > 2)
								{
									feature.Description = array2[2];
								}
								if (feature.Type != FEATURE_TYPE.Cylinder && (feature.Type != FEATURE_TYPE.Point || string.IsNullOrEmpty(text) || !(feature.ID == text)))
								{
									dicFeatures.Add(result, feature);
									text = ((feature.Type != FEATURE_TYPE.Plane) ? string.Empty : feature.ID);
									num = result;
									flag = true;
								}
							}
						}
						else
						{
							if (!flag)
							{
								continue;
							}
							if (array.Length == 0)
							{
								flag = false;
								num = -1;
							}
							else if (num > 0 && dicFeatures[num] != null)
							{
								string[] array3 = FixedWidthParser.ParseLine(empty);
								float result2 = -1f;
								Measurement measurement = new Measurement();
								measurement.ParameterName = array3[0];
								if (array3.Length > 1 && float.TryParse(array3[1], out result2))
								{
									measurement.MeasuredValue = result2;
								}
								if (array3.Length > 2 && float.TryParse(array3[2], out result2))
								{
									measurement.NominalValue = result2;
								}
								if (array3.Length > 3 && float.TryParse(array3[3], out result2))
								{
									measurement.UpperToleranceLimit = result2;
								}
								if (array3.Length > 4 && float.TryParse(array3[4], out result2))
								{
									measurement.LowerToleranceLimit = result2;
								}
								if (array3.Length > 5 && float.TryParse(array3[5], out result2))
								{
									measurement.Deviation = result2;
								}
								if (array3.Length > 6)
								{
									measurement.Result = array3[6];
								}
								dicFeatures[num].Measurements.Add(measurement);
							}
						}
					}
				}
				OutputLog.Write(Path.GetFileName(filePathName) + " " + clsLocale.GetString("IDS_MSG_COMPLETE_LOAD_NC_FILE"));
			}
			catch (Exception ex)
			{
				OutputLog.Write(clsLocale.GetString("IDS_MSG_EXCEPTION_CMM_FILE") + ex.Message);
			}
		}
	}
}
