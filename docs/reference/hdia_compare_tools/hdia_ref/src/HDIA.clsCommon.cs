using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace HDIA
{
	public static class clsCommon
	{
		public static bool OpenProgressBox(string msg) { return true; }

		public static string NumberToAlphabet(int number)
		{
			if (number < 1 || number > 26)
			{
				return string.Empty;
			}
			return ((char)(65 + number - 1)).ToString();
		}

		public static int AlphabetToNumber(string text)
		{
			if (string.IsNullOrWhiteSpace(text))
			{
				return 0;
			}
			text = text.Trim().ToUpper();
			if (int.TryParse(text, out var result) && result >= 0 && result <= 99)
			{
				return result;
			}
			char c = text[0];
			if (c < 'A' || c > 'Z')
			{
				return 0;
			}
			return c - 65 + 1;
		}

		public static string GetCurrentOperationFullName()
		{
			if (string.IsNullOrEmpty(clsNCData.OperationName) && string.IsNullOrEmpty(clsNCData.OperationColumn) && string.IsNullOrEmpty(clsNCData.MachineNumber))
			{
				return "";
			}
			return clsNCData.OperationName + clsNCData.OperationColumn + "-" + clsNCData.MachineNumber;
		}

		public static string GetCurrentEquip_cd()
		{
			if (string.IsNullOrEmpty(clsNCData.OperationName) && string.IsNullOrEmpty(clsNCData.MachineNumber))
			{
				return "";
			}
			return clsNCData.OperationName + clsNCData.MachineNumber;
		}

		public static string GetDataPath()
		{
			return Env.DataPath;
		}

		public static string GetLogDataPath()
		{
			return Path.Combine(Env.DataPath, "Logs");
		}

		public static bool HasDuplicateIgnoringSign(string x, string y, string z)
		{
			List<string> list = (from v in new List<string> { x, y, z }
				where !string.IsNullOrEmpty(v)
				select v.Replace("-", "")).ToList();
			return list.Count != list.Distinct().Count();
		}

		public static bool IsEqualDiameter(string srcDia, float targetDia)
		{
			if (float.IsNaN(targetDia))
			{
				return false;
			}
			foreach (float item in ParseDiameters(srcDia, '/'))
			{
				if (Math.Truncate(item * 1000f) / 1000.0 == Math.Truncate(targetDia * 1000f) / 1000.0)
				{
					return true;
				}
			}
			string[] array = srcDia.Split(new char[1] { '/' }, StringSplitOptions.RemoveEmptyEntries);
			for (int i = 0; i < array.Length; i++)
			{
				string text = array[i].Trim();
				if (text.StartsWith("M", StringComparison.OrdinalIgnoreCase) && IsTapDrillMatch(text, targetDia))
				{
					return true;
				}
			}
			return false;
		}

		public static bool IsTapDrillMatch(string tapDrillInfo, float targetDia)
		{
			if (string.IsNullOrWhiteSpace(tapDrillInfo))
			{
				return false;
			}
			string[] array = tapDrillInfo.Trim().Replace("×", "*").Replace("X", "*")
				.Replace("x", "*")
				.Replace(" ", "")
				.Substring(1)
				.Split('*');
			if (array.Length != 2)
			{
				return false;
			}
			if (!float.TryParse(array[0], out var result))
			{
				return false;
			}
			if (!float.TryParse(array[1], out var result2))
			{
				return false;
			}
			float num = result - result2;
			if (targetDia >= num - 0.1f)
			{
				return targetDia <= num + 0.1f;
			}
			return false;
		}

		public static float ConvertTapDrillToDrill(string tapDrillInfo)
		{
			if (string.IsNullOrWhiteSpace(tapDrillInfo))
			{
				return -1f;
			}
			switch (tapDrillInfo.Trim().Replace("×", "*").Replace("X", "*")
				.Replace("x", "*")
				.Replace(" ", ""))
			{
			case "M3*0.5":
				return 2.5f;
			case "M4*0.7":
				return 3.3f;
			case "M5*0.8":
				return 4.2f;
			case "M6*1.0":
				return 5f;
			case "M8*1.25":
				return 6.8f;
			case "M10*1.5":
				return 8.5f;
			case "M12*1.75":
				return 10.2f;
			case "M16*2.0":
				return 14f;
			case "M20*2.5":
				return 17.5f;
			case "M22*1.5":
				return 21.25f;
			case "PT1/16*0.907":
				return 6f;
			case "PT1/8*0.907":
				return 8.6f;
			case "PT1/4*1.33":
			case "PT1/4*1.337":
				return 11.8f;
			case "PT3/8*1.33":
			case "PT3/8*1.337":
				return 14.2f;
			case "PT1/2*1.81":
			case "PT1/2*1.814":
				return 18.6f;
			case "PT3/4*1.81":
			case "PT3/4*1.814":
				return 24f;
			case "PT1*2.30":
			case "PT1*2.309":
				return 30f;
			default:
				return -1f;
			}
		}

		public static string FormatValue(double val)
		{
			string text = val.ToString("0.###");
			if (!text.Contains("."))
			{
				text += ".0";
			}
			return text;
		}

		public static Encoding DetectEncoding(string path)
		{
			byte[] array = File.ReadAllBytes(path);
			if (array.Length >= 3 && array[0] == 239 && array[1] == 187 && array[2] == 191)
			{
				return Encoding.UTF8;
			}
			bool flag = true;
			byte[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				if (array2[i] >= 128)
				{
					flag = false;
					break;
				}
			}
			if (flag)
			{
				return Encoding.ASCII;
			}
			if (IsValidUtf8(array))
			{
				return Encoding.UTF8;
			}
			return Encoding.GetEncoding("euc-kr");
		}

		public static bool IsValidUtf8(byte[] bytes)
		{
			int num = 0;
			while (num < bytes.Length)
			{
				if (bytes[num] <= 127)
				{
					num++;
					continue;
				}
				if (bytes[num] >= 194 && bytes[num] <= 223)
				{
					if (num + 1 >= bytes.Length || bytes[num + 1] < 128 || bytes[num + 1] > 191)
					{
						return false;
					}
					num += 2;
					continue;
				}
				if (bytes[num] >= 224 && bytes[num] <= 239)
				{
					if (num + 2 >= bytes.Length)
					{
						return false;
					}
					if (bytes[num + 1] < 128 || bytes[num + 1] > 191)
					{
						return false;
					}
					if (bytes[num + 2] < 128 || bytes[num + 2] > 191)
					{
						return false;
					}
					num += 3;
					continue;
				}
				if (bytes[num] >= 240 && bytes[num] <= 244)
				{
					if (num + 3 >= bytes.Length)
					{
						return false;
					}
					if (bytes[num + 1] < 128 || bytes[num + 1] > 191)
					{
						return false;
					}
					if (bytes[num + 2] < 128 || bytes[num + 2] > 191)
					{
						return false;
					}
					if (bytes[num + 3] < 128 || bytes[num + 3] > 191)
					{
						return false;
					}
					num += 4;
					continue;
				}
				return false;
			}
			return true;
		}

		public static List<float> ParseDiameters(string ncDiameter, char chSeperate)
		{
			List<float> list = new List<float>();
			if (string.IsNullOrWhiteSpace(ncDiameter))
			{
				return list;
			}
			if (ncDiameter.ToUpper().Contains("PT"))
			{
				float num = ConvertTapDrillToDrill(ncDiameter);
				if (num > 0f)
				{
					list.Add(num);
				}
				return list;
			}
			string[] array = ncDiameter.Split(new char[1] { chSeperate }, StringSplitOptions.RemoveEmptyEntries);
			foreach (string text in array)
			{
				if (!text.StartsWith("M") && float.TryParse(new string(text.Split(' ')[0].Where((char c) => char.IsDigit(c) || c == '.' || c == '-').ToArray()), out var result))
				{
					list.Add(result);
				}
			}
			return list;
		}

		public static bool IsValidValue(float fValue)
		{
			if (!float.IsNaN(fValue))
			{
				return !float.IsInfinity(fValue);
			}
			return false;
		}

		public static float GetBestTranslation(List<clsRefCMMMeasurementInfo> infoList)
		{
			if (infoList == null || infoList.Count == 0)
			{
				return 0f;
			}
			float num = 0f;
			foreach (clsRefCMMMeasurementInfo info in infoList)
			{
				num += info.Measurement.NominalValue - info.Measurement.MeasuredValue;
			}
			return (float)Math.Round(num / (float)infoList.Count, 3);
		}
	}
}
