using System;
using System.Collections.Generic;
using KAlign.Core.Common;

namespace KAlign.Core.Model
{
    public enum Axis { None, X, Y, Z, MinusX, MinusY, MinusZ }

    public enum FeatureType { Hole, Plane, Point, Cylinder }

    public class Measurement
    {
        public string ParameterName = "";
        public float MeasuredValue;
        public float NominalValue;
        public float UpperToleranceLimit;
        public float LowerToleranceLimit;
        public float Deviation;
        public string Result = "";
    }

    public class CmmFeature
    {
        public FeatureType Type = FeatureType.Hole;
        public string Id = "";
        public string ToolNumbers;
        public string Description = "";
        public List<Measurement> Measurements = new List<Measurement>();

        public float GetDiameter()
        {
            foreach (Measurement m in Measurements)
                if (m.ParameterName.ToUpper() == "D") return m.NominalValue;
            return float.NaN;
        }
    }

    /// <summary>측정치 참조 + 임계 초과 표시 (clsRefCMMMeasurementInfo)</summary>
    public class RefInfo : Util.RefInfoLike
    {
        public string FeatureId;
        public Measurement Measurement;
        public bool IsErrorThreshold;
        public float Nominal { get { return Measurement.NominalValue; } }
        public float Measured { get { return Measurement.MeasuredValue; } }
    }

    public class HoleChartItem
    {
        public string HoleName = "";
        public string TopPriorityTool = "";
        public List<string> ToolList = new List<string>();
    }

    public class CorrectedResult
    {
        public string FeatureId = "";
        public string ParameterName = "";
        public float MeasuredValue = float.NaN, NominalValue = float.NaN, Upper = float.NaN, Lower = float.NaN, Deviation = float.NaN;
        public string CmmResult = "";
        public float TranslationAngle = float.NaN;      // 각도값
        public float Translation1st = float.NaN;        // 공정값
        public float Translation2nd = float.NaN;        // 개별값
        public float CorrectedValue = float.NaN;
        public float CorrectedDeviation = float.NaN;
        public float CorrectedResultValue = float.NaN;  // 판정값 (0 = OK)
        public bool Ok;
        public bool ErrAngle, ErrCoordinate, ErrFeature;
    }

    public class NcFeature
    {
        public string Id = "";
        public float ErrorThreshold = 100f;
        public bool IsFeatureCorrection;
        public bool IsSave = true;
        public List<CmmFeature> RefCmm = new List<CmmFeature>();
        public List<CorrectedResult> Results = new List<CorrectedResult>();
        public List<float> TranslationX = new List<float>(), TranslationY = new List<float>(), TranslationZ = new List<float>();
        public float[] Avr = { float.NaN, float.NaN, float.NaN };
        public List<RefInfo> ErrorList = new List<RefInfo>();

        public void ClearComputeData()
        {
            Results.Clear();
            TranslationX.Clear(); TranslationY.Clear(); TranslationZ.Clear();
            Avr = new[] { float.NaN, float.NaN, float.NaN };
            ErrorList.Clear();
        }
    }

    public class OperationGroup
    {
        public string Key = "";
        public string MachiningType = "";
        public string Diameter = "";
        public string AngleA = "";
        public string AngleB = "";
        public string CuttingNo = "";
        public float ErrorThreshold = 100f;
        public float[] T = { float.NaN, float.NaN, float.NaN };
        public Axis[] AxisMap = { Axis.None, Axis.None, Axis.None };
        public bool[] Invert = { false, false, false };
        public bool IsSave = true;
        public List<NcFeature> Features = new List<NcFeature>();
        public List<RefInfo> ErrorList = new List<RefInfo>();

        /// <summary>계산·판정 단계에서 쓰는 각도 키 (A 우선)</summary>
        public string AngleKey { get { return !string.IsNullOrEmpty(AngleA) ? AngleA : AngleB; } }

        public void ClearComputeData()
        {
            T = new[] { float.NaN, float.NaN, float.NaN };
            ErrorList.Clear();
        }
    }

    public class OperationItem
    {
        public string OpName = "";
        public bool CalcInAngle = true;
        public bool CalcInOperation = true;
    }

    public class AngleGroup
    {
        public List<OperationItem> Ops = new List<OperationItem>();
        public float[] T = { float.NaN, float.NaN, float.NaN };
        public float ErrorThreshold = 100f;
        public string BlockName = "";
        public List<RefInfo> ErrorList = new List<RefInfo>();
        /// <summary>Config.ini 에 ANGLE_PHxxxx(또는 ANGLE_Nxxxx) 가 있으면 그 축 매핑(±포함, Invert 없음). 없으면 null → 첫 공정의 축 매핑을 쓴다(원본 동작).</summary>
        public Axis[] AxisMap;

        public void ClearComputeData()
        {
            T = new[] { float.NaN, float.NaN, float.NaN };
        }

        public bool IsCalcInOperation(string op)
        {
            foreach (OperationItem o in Ops) if (o.OpName == op) return o.CalcInOperation;
            return false;
        }
    }
}
