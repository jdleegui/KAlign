using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace HDIA
{
	public class IniControl
	{
		public static readonly uint SectionBufferSize = 1024u;

		public static readonly uint PairBufferSize = 16384u;

		protected string _szFileName;

		public static Dictionary<string, Dictionary<string, string>> dicSectionConfig = new Dictionary<string, Dictionary<string, string>>();

		public static Dictionary<string, List<string>> dicEquivalentOperation = new Dictionary<string, List<string>>();

		[DllImport("kernel32")]
		public static extern bool WritePrivateProfileString(string lpAppName, string lpKeyName, string lpString, string lpFileName);

		[DllImport("kernel32")]
		public static extern uint GetPrivateProfileInt(string lpAppName, string lpKeyName, int nDefault, string lpFileName);

		[DllImport("kernel32")]
		public static extern int GetPrivateProfileString(string lpAppName, string lpKeyName, string lpDefault, StringBuilder lpReturnedString, int nSize, string lpFileName);

		[DllImport("kernel32.dll")]
		public static extern int GetPrivateProfileSection(string lpAppName, byte[] lpszReturnBuffer, int nSize, string lpFileName);

		[DllImport("kernel32.dll")]
		public static extern uint GetPrivateProfileSectionNames(byte[] lpSections, uint nSize, string lpFileName);

		public static string GetConfigFilePath()
		{
			return Env.ConfigPath;
		}

		public static bool LoadConfigData()
		{
			string configFilePath = GetConfigFilePath();
			if (!File.Exists(configFilePath))
			{
				return false;
			}
			string[] sectionNames = GetSectionNames(configFilePath);
			List<string> list = new List<string>();
			for (int i = 0; i < sectionNames.Length; i++)
			{
				if (!dicSectionConfig.ContainsKey(sectionNames[i]))
				{
					dicSectionConfig[sectionNames[i]] = new Dictionary<string, string>();
				}
				list = GetKeys(configFilePath, sectionNames[i]);
				for (int j = 0; j < list.Count; j++)
				{
					string ini = getIni(configFilePath, sectionNames[i], list[j]);
					dicSectionConfig[sectionNames[i]][list[j]] = ini;
				}
			}
			ResetEquivalentOperationList();
			return true;
		}

		public static void ResetEquivalentOperationList()
		{
			dicEquivalentOperation.Clear();
			string key = "EquivalentOperationList_" + clsNCData.OperationName;
			if (!dicSectionConfig.TryGetValue(key, out var value))
			{
				return;
			}
			foreach (KeyValuePair<string, string> item in value)
			{
				List<string> list = new List<string>();
				string[] array = item.Value.Split(new char[1] { ',' }, StringSplitOptions.RemoveEmptyEntries);
				foreach (string text in array)
				{
					list.Add(text.Trim());
				}
				dicEquivalentOperation[item.Key] = list;
			}
		}

		public static int GetEquivalentOperationListCount()
		{
			return dicEquivalentOperation.Count;
		}

		public static List<string> GetEquivalentOperationListByIndex(int index)
		{
			if (index < 0 || index >= dicEquivalentOperation.Count)
			{
				return null;
			}
			return dicEquivalentOperation.ElementAt(index).Value;
		}

		public static string GetSectionConfig(string IpAppName, string IpKeyName)
		{
			string result = string.Empty;
			if (dicSectionConfig.ContainsKey(IpAppName) && dicSectionConfig[IpAppName].ContainsKey(IpKeyName))
			{
				result = dicSectionConfig[IpAppName][IpKeyName];
			}
			return result;
		}

		public static int ReadInteger(string fileName, string IpAppName, string IpKeyName, int Default)
		{
			try
			{
				StringBuilder stringBuilder = new StringBuilder(255);
				GetPrivateProfileString(IpAppName, IpKeyName, "error", stringBuilder, 255, fileName);
				if (stringBuilder.ToString() == "error")
				{
					return Default;
				}
				return Convert.ToInt16(stringBuilder.ToString());
			}
			catch
			{
				return Default;
			}
		}

		public static bool ReadBool(string fileName, string IpAppName, string IpKeyName)
		{
			StringBuilder stringBuilder = new StringBuilder(255);
			GetPrivateProfileString(IpAppName, IpKeyName, "error", stringBuilder, 255, fileName);
			if (stringBuilder.ToString().ToUpper() == "TRUE" || stringBuilder.ToString() == "1")
			{
				return true;
			}
			return false;
		}

		public static string getIni(string fileName, string IpAppName, string IpKeyName, string Default)
		{
			StringBuilder stringBuilder = new StringBuilder(255);
			GetPrivateProfileString(IpAppName, IpKeyName, "error", stringBuilder, 255, fileName);
			if (stringBuilder.ToString() == "error")
			{
				return Default;
			}
			return stringBuilder.ToString();
		}

		public static string getIni(string fileName, string IpAppName, string IpKeyName)
		{
			StringBuilder stringBuilder = new StringBuilder(255);
			GetPrivateProfileString(IpAppName, IpKeyName, "error", stringBuilder, 255, fileName);
			return stringBuilder.ToString();
		}

		public static bool setIni(string fileName, string IpAppName, string IpKeyName, string IpValue)
		{
			WritePrivateProfileString(IpAppName, IpKeyName, IpValue, fileName);
			return true;
		}

		public static bool setIni(string filePath, string fileName, string IpAppName, string IpKeyName, string IpValue)
		{
			string lpFileName = filePath + fileName;
			WritePrivateProfileString(IpAppName, IpKeyName, IpValue, lpFileName);
			return true;
		}

		public static List<string> GetKeys(string iniFile, string category)
		{
			try
			{
				byte[] array = new byte[4096];
				GetPrivateProfileSection(category, array, 4096, iniFile);
				string[] array2 = Encoding.ASCII.GetString(array).Trim(default(char)).Split(default(char));
				List<string> list = new List<string>();
				string[] array3 = array2;
				foreach (string text in array3)
				{
					if (text.Length <= 0)
					{
						return list;
					}
					if (text.IndexOf("#") != 0 && text.Contains("="))
					{
						list.Add(text.Substring(0, text.IndexOf("=")));
					}
				}
				return list;
			}
			catch (Exception)
			{
				throw;
			}
		}

		public static List<string> GetValue(string iniFile, string category)
		{
			byte[] array = new byte[2048];
			int privateProfileSection = GetPrivateProfileSection(category, array, 2048, iniFile);
			string[] array2 = Encoding.Unicode.GetString(array, 0, privateProfileSection * 2).Trim(default(char)).Split(new char[1], StringSplitOptions.RemoveEmptyEntries);
			List<string> list = new List<string>();
			string[] array3 = array2;
			foreach (string text in array3)
			{
				list.Add(text.Substring(text.IndexOf("=") + 1, text.Length - text.IndexOf("=") - 1));
			}
			return list;
		}

		public static string[] GetSectionNames(string iniFile)
		{
			byte[] array = new byte[SectionBufferSize];
			if (GetPrivateProfileSectionNames(array, SectionBufferSize, iniFile) == 0)
			{
				return null;
			}
			return Encoding.Default.GetString(array).Split(new char[1], StringSplitOptions.RemoveEmptyEntries);
		}
	}
}
