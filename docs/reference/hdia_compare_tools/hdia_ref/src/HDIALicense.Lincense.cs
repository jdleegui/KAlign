using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

using HDIA;
namespace HDIALicense
{
	internal class Lincense
	{
		public static string GetLicenseFilePath()
		{
			return HDIA.Env.LicensePath;
		}

		public static byte[] CreateAesKey(string cpCode)
		{
			using (SHA256 sHA = SHA256.Create())
			{
				return sHA.ComputeHash(Encoding.UTF8.GetBytes(cpCode));
			}
		}

		public static string CreateLicense(string cpCode, string operation)
		{
			string text = DateTime.Now.ToString("yyyyMMdd");
			string value = operation + "|" + text;
			byte[] key = CreateAesKey(cpCode);
			byte[] bytes = Encoding.UTF8.GetBytes("1234567890ABCDEF");
			using (Aes aes = Aes.Create())
			{
				aes.Key = key;
				aes.IV = bytes;
				ICryptoTransform transform = aes.CreateEncryptor();
				using (MemoryStream memoryStream = new MemoryStream())
				{
					using (CryptoStream stream = new CryptoStream(memoryStream, transform, CryptoStreamMode.Write))
					{
						using (StreamWriter streamWriter = new StreamWriter(stream))
						{
							streamWriter.Write(value);
						}
					}
					return Convert.ToBase64String(memoryStream.ToArray());
				}
			}
		}

		public static string DecryptLicense(string cpCode, string license)
		{
			try
			{
				byte[] key = CreateAesKey(cpCode);
				byte[] bytes = Encoding.UTF8.GetBytes("1234567890ABCDEF");
				byte[] buffer = Convert.FromBase64String(license);
				using (Aes aes = Aes.Create())
				{
					aes.Key = key;
					aes.IV = bytes;
					ICryptoTransform transform = aes.CreateDecryptor();
					using (MemoryStream stream = new MemoryStream(buffer))
					{
						using (CryptoStream stream2 = new CryptoStream(stream, transform, CryptoStreamMode.Read))
						{
							using (StreamReader streamReader = new StreamReader(stream2))
							{
								return streamReader.ReadToEnd();
							}
						}
					}
				}
			}
			catch
			{
				return string.Empty;
			}
		}

		public static string[] GetOperations(string plainText)
		{
			if (string.IsNullOrEmpty(plainText))
			{
				return new string[0];
			}
			string[] array = plainText.Split('|');
			if (array.Length == 0)
			{
				return new string[0];
			}
			return array[0].Split(new char[1] { ',' }, StringSplitOptions.RemoveEmptyEntries);
		}

		public static bool IsValidOperationLicecse(string plainText, string currentOperationName)
		{
			string[] operations = GetOperations(plainText);
			if (operations != null && operations.Length != 0)
			{
				string[] array = operations;
				for (int i = 0; i < array.Length; i++)
				{
					if (string.Equals(array[i], currentOperationName, StringComparison.OrdinalIgnoreCase))
					{
						return true;
					}
				}
			}
			return false;
		}
	}
}
