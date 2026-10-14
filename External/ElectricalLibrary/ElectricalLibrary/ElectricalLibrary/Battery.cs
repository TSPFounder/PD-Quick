using System;
using System.Text.Json;
using CAD;
using SE_Library;

namespace Power
{
    public class Battery : SE_System
    {
        //  ****************************************************************************************
        //  INITIALIZATIONS
        //
        //  ************************************************************
        #region

        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  ENUMERATIONS
        //
        //  ************************************************************
        #region
        public enum Battery_TypeEnum
        {
            Lipo = 0,
            LeadAcid,
            NiCad,
            NMH,
            LiIon,
            LiFe,
            Other
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  BATTERY CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public Battery()
        {
            //  Parameter Types
            Weight.MyParameterType = CAD_Parameter.ParameterType.Double;
            PanelLeadGauge.MyParameterType = CAD_Parameter.ParameterType.String;
            ChargeLevel.MyParameterType = CAD_Parameter.ParameterType.Double;
            MaxCurrent.MyParameterType = CAD_Parameter.ParameterType.Double;
            Capacity.MyParameterType = CAD_Parameter.ParameterType.Double;
            MaxDischargeRate.MyParameterType = CAD_Parameter.ParameterType.Double;
            MaxChargeRate.MyParameterType = CAD_Parameter.ParameterType.Double;
            InternalResistance.MyParameterType = CAD_Parameter.ParameterType.Double;
            NominalVoltage.MyParameterType = CAD_Parameter.ParameterType.Double;
            FullChargeVoltage.MyParameterType = CAD_Parameter.ParameterType.Double;
            StorageVoltage.MyParameterType = CAD_Parameter.ParameterType.Double;
            MinOperatingTemp.MyParameterType = CAD_Parameter.ParameterType.Double;
            MaxOperatingTemp.MyParameterType = CAD_Parameter.ParameterType.Double;
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        //
        //  Identification
        public String Make { get; set; } = string.Empty;
        public String Model { get; set; } = string.Empty;
        public String Version { get; set; } = string.Empty;
        //
        //  Dimensions
        public CAD_Dimension Length { get; set; }
        public CAD_Dimension Width { get; set; }
        public CAD_Dimension Height { get; set; }
        public List<CAD_Dimension> MyDimensions { get; set; } = new();
        //
        //  States
        public CAD_Parameter ChargeLevel { get; set; } = new();  //  %
        //
        //  Physical Properties
        public CAD_Parameter Weight { get; set; } = new();
        public CAD_Parameter PanelLeadGauge { get; set; } = new();
        public Battery_TypeEnum BatteryType { get; set; }
        public int NumCells { get; set; }
        public int NumChargeCycles { get; set; }
        //
        //  Performance
        public CAD_Parameter MaxCurrent { get; set; } = new();          //  Amps
        public CAD_Parameter Capacity { get; set; } = new();            //  mAh
        public CAD_Parameter MaxDischargeRate { get; set; } = new();    //  C
        public CAD_Parameter MaxChargeRate { get; set; } = new();       //  C
        public CAD_Parameter InternalResistance { get; set; } = new();  //  mΩ
        public CAD_Parameter NominalVoltage { get; set; } = new();      //  Volts
        public CAD_Parameter FullChargeVoltage { get; set; } = new();   //  Volts
        public CAD_Parameter StorageVoltage { get; set; } = new();      //  Volts
        public CAD_Parameter MinOperatingTemp { get; set; } = new();    //  deg Celsius
        public CAD_Parameter MaxOperatingTemp { get; set; } = new();    //  deg Celsius
        //
        //  Owned & Owning Objects
        public CAD_Part DischargeConnector { get; set; }
        public CAD_Part BalanceConnector { get; set; }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        //
        //  To JSON
        public string ToJson()
        {
            return JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
        }
        //
        //  From JSON
        public static Battery? FromJson(string json)
        {
            return JsonSerializer.Deserialize<Battery>(json);
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  EVENTS
        //
        //  ************************************************************
        #region

        #endregion
        //  *****************************************************************************************
    }
}
