using System;
using System.Collections.Generic;
using Mathematics;

namespace FEMAP_Library
{
    //  *****************************************************************************************
    //  FEMAP_FUNCTION
    //
    //  Tabular X-Y function used to vary loads and material values with time, temperature or
    //  frequency.  Evaluate interpolates linearly and holds the end values beyond the table.
    //  ************************************************************
    public class FEMAP_Function : FEMAP_Entity
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        #region
        private readonly List<(double X, double Y)> _Points = new();
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  ENUMERATIONS
        //
        //  ************************************************************
        #region
        public enum FunctionTypeEnum
        {
            Dimensionless = 0,
            VsTime,
            VsTemperature,
            VsFrequency,
            StressVsStrain,
            DampingVsFrequency,
            Other
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  FEMAP_FUNCTION CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_Function() { }

        public FEMAP_Function(int femapId, string? name, FunctionTypeEnum type) : base(femapId, name)
        {
            FunctionType = type;
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public override FEMAP_EntityTypeEnum EntityType => FEMAP_EntityTypeEnum.Function;
        public FunctionTypeEnum FunctionType { get; set; } = FunctionTypeEnum.Dimensionless;
        //
        //  Table points, kept sorted by X
        public IReadOnlyList<(double X, double Y)> Points => _Points;
        //
        //  Optional closed-form definition the table was sampled from
        public Equation? MyEquation { get; set; }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        //
        //  Add a point; an existing point at the same X is replaced
        public FEMAP_Function AddPoint(double x, double y)
        {
            int index = _Points.FindIndex(p => p.X >= x);
            if (index < 0)
                _Points.Add((x, y));
            else if (_Points[index].X == x)
                _Points[index] = (x, y);
            else
                _Points.Insert(index, (x, y));
            return this;
        }

        public void ClearPoints() => _Points.Clear();

        public double Evaluate(double x)
        {
            if (_Points.Count == 0)
                throw new InvalidOperationException($"Function {FEMAP_ID} has no points.");
            if (x <= _Points[0].X) return _Points[0].Y;
            if (x >= _Points[^1].X) return _Points[^1].Y;

            int upper = _Points.FindIndex(p => p.X >= x);
            var (x0, y0) = _Points[upper - 1];
            var (x1, y1) = _Points[upper];
            return y0 + (y1 - y0) * (x - x0) / (x1 - x0);
        }
        #endregion
        //  *****************************************************************************************
    }
}
