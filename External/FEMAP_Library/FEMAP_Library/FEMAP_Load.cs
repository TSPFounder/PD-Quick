using System;
using Mathematics;

namespace FEMAP_Library
{
    public class FEMAP_Load : FEMAP_BoundaryCondition
    {
        //  *****************************************************************************************
        //  ENUMERATIONS
        //
        //  ************************************************************
        #region
        public enum LoadTypeEnum
        {
            //  Structural (vector)
            Force = 0,
            Moment,
            EnforcedDisplacement,
            EnforcedRotation,
            Velocity,
            Acceleration,
            BodyAcceleration,
            RotationalVelocity,
            //  Structural (scalar)
            Pressure,
            //  Thermal (scalar)
            Temperature,
            HeatFlux,
            HeatGeneration,
            Convection,
            Radiation,
            Other
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  FEMAP_LOAD CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_Load() { }

        public FEMAP_Load(int femapId, string? name, LoadTypeEnum type, double magnitude,
                          Vector? direction = null) : base(femapId, name)
        {
            LoadType = type;
            Magnitude = magnitude;
            Direction = direction;
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public override FEMAP_EntityTypeEnum EntityType => FEMAP_EntityTypeEnum.Load;
        public LoadTypeEnum LoadType { get; set; } = LoadTypeEnum.Force;
        public double Magnitude { get; set; }
        //
        //  Direction for vector loads; only its orientation is used, not its length
        public Vector? Direction { get; set; }
        //
        //  Optional scaling of Magnitude over time / temperature / frequency
        public FEMAP_Function? MyFunction { get; set; }
        //
        //  Element face for face loads (pressure, heat flux); 1 = top face of a plate
        public int FaceNumber { get; set; } = 1;

        public bool IsScalar => LoadType is LoadTypeEnum.Pressure or LoadTypeEnum.Temperature
            or LoadTypeEnum.HeatFlux or LoadTypeEnum.HeatGeneration
            or LoadTypeEnum.Convection or LoadTypeEnum.Radiation;

        public bool IsThermal => LoadType is LoadTypeEnum.Temperature or LoadTypeEnum.HeatFlux
            or LoadTypeEnum.HeatGeneration or LoadTypeEnum.Convection or LoadTypeEnum.Radiation;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        //
        //  Magnitude at a point on the function's X axis (time, temperature, ...)
        public double MagnitudeAt(double x) => Magnitude * (MyFunction?.Evaluate(x) ?? 1.0);
        //
        //  Cartesian components of a vector load: unit Direction scaled by Magnitude
        public (double X, double Y, double Z) GetComponents()
        {
            if (IsScalar)
                throw new InvalidOperationException($"{LoadType} is a scalar load and has no components.");
            if (Direction is null)
                throw new InvalidOperationException($"Load {FEMAP_ID} has no direction.");

            var (x, y, z) = Direction.ToCartesianComponents();
            double length = Math.Sqrt(x * x + y * y + z * z);
            if (length == 0.0)
                throw new InvalidOperationException($"Load {FEMAP_ID} has a zero-length direction.");

            double scale = Magnitude / length;
            return (x * scale, y * scale, z * scale);
        }

        public static FEMAP_Load Force(double fx, double fy, double fz, int femapId = 0, string? name = "Force")
        {
            double magnitude = Math.Sqrt(fx * fx + fy * fy + fz * fz);
            return new(femapId, name, LoadTypeEnum.Force, magnitude, Vector.FromCartesian(fx, fy, fz));
        }

        public static FEMAP_Load Pressure(double pressure, int femapId = 0, string? name = "Pressure") =>
            new(femapId, name, LoadTypeEnum.Pressure, pressure);

        public static FEMAP_Load Gravity(double gx, double gy, double gz, int femapId = 0, string? name = "Gravity")
        {
            double magnitude = Math.Sqrt(gx * gx + gy * gy + gz * gz);
            return new(femapId, name, LoadTypeEnum.BodyAcceleration, magnitude, Vector.FromCartesian(gx, gy, gz));
        }

        public static FEMAP_Load Temperature(double temperature, int femapId = 0, string? name = "Temperature") =>
            new(femapId, name, LoadTypeEnum.Temperature, temperature);
        #endregion
        //  *****************************************************************************************
    }
}
