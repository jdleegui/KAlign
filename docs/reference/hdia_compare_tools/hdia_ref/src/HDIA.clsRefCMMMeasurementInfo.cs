namespace HDIA
{
	public class clsRefCMMMeasurementInfo
	{
		public string FeatureID { get; set; }

		public clsCMMData.Measurement Measurement { get; set; }

		public bool IsErrorThreshold { get; set; }
	}
}
