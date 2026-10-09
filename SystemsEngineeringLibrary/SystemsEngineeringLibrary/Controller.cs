#nullable enable
using System;

namespace SE_Library
{
    /// <summary>Single-loop feedback controller. Update uses derivative on measurement to avoid setpoint kick.</summary>
    public sealed class Controller : SE_System
    {
        // Preserve existing enum values for saved controller records.
        public enum ControllerTypeEnum { Flight = 0, ElectronicSpeed, Other }
        public enum ControlModeEnum { PID = 0, P, PI, PD, Manual }
        public enum ControlDirectionEnum { Direct = 0, Reverse }

        public Controller() { }
        public Controller(string name, ControllerTypeEnum controllerType)
        {
            Name = name;
            ControllerType = controllerType;
        }

        public ControllerTypeEnum ControllerType { get; set; } = ControllerTypeEnum.Other;
        public ControlModeEnum ControlMode { get; set; } = ControlModeEnum.PID;
        /// <summary>Direct uses setpoint minus measurement; Reverse changes its sign.</summary>
        public ControlDirectionEnum ControlDirection { get; set; }
        /// <summary>ID of the controlled plant, avoiding a cyclic object reference.</summary>
        public string ControlledPlantId { get; set; } = "";
        public string InputUnits { get; set; } = "";
        public string OutputUnits { get; set; } = "";
        public double Setpoint { get; set; }
        public double ProportionalGain { get; set; } = 1;
        /// <summary>Integral gain per second.</summary>
        public double IntegralGain { get; set; }
        /// <summary>Derivative gain in seconds.</summary>
        public double DerivativeGain { get; set; }
        public double SampleTimeSeconds { get; set; } = 0.01;
        public double OutputMinimum { get; set; } = -double.MaxValue;
        public double OutputMaximum { get; set; } = double.MaxValue;
        public double IntegralMinimum { get; set; } = -double.MaxValue;
        public double IntegralMaximum { get; set; } = double.MaxValue;
        public double OutputBias { get; set; }
        public double ManualOutput { get; set; }
        public double Deadband { get; set; }
        public double DerivativeFilterTimeSeconds { get; set; }
        public bool AntiWindupEnabled { get; set; } = true;
        public bool IsEnabled { get; set; } = true;

        // Public state permits saving and resuming a controller with its system JSON.
        public double IntegralTerm { get; set; }
        public double FilteredMeasurementDerivative { get; set; }
        public double PreviousMeasurement { get; set; }
        public bool HasPreviousMeasurement { get; set; }
        public double LastError { get; set; }
        public double Output { get; set; }

        public void ValidateConfiguration()
        {
            foreach (var value in new[] { Setpoint, ProportionalGain, IntegralGain, DerivativeGain,
                SampleTimeSeconds, OutputMinimum, OutputMaximum, IntegralMinimum, IntegralMaximum,
                OutputBias, ManualOutput, Deadband, DerivativeFilterTimeSeconds, IntegralTerm,
                FilteredMeasurementDerivative, PreviousMeasurement, LastError, Output })
                if (!double.IsFinite(value)) throw new ArgumentException("Controller values must be finite.");
            if (SampleTimeSeconds <= 0 || DerivativeFilterTimeSeconds < 0 || Deadband < 0)
                throw new ArgumentException("Sample time must be positive; filter time and deadband must be nonnegative.");
            if (ProportionalGain < 0 || IntegralGain < 0 || DerivativeGain < 0)
                throw new ArgumentException("Gains must be nonnegative; use ControlDirection to reverse the action.");
            if (OutputMinimum > OutputMaximum || IntegralMinimum > IntegralMaximum)
                throw new ArgumentException("Minimum limits must not exceed maximum limits.");
            if (!Enum.IsDefined(typeof(ControlModeEnum), ControlMode) ||
                !Enum.IsDefined(typeof(ControlDirectionEnum), ControlDirection))
                throw new ArgumentException("Unknown control mode or direction.");
        }

        public double CalculateError(double measurement)
        {
            ValidateConfiguration();
            if (!double.IsFinite(measurement)) throw new ArgumentOutOfRangeException(nameof(measurement));
            var error = (Setpoint - measurement) * (ControlDirection == ControlDirectionEnum.Direct ? 1 : -1);
            if (!double.IsFinite(error)) throw new ArithmeticException("Controller error overflowed.");
            return Math.Abs(error) <= Deadband ? 0 : error;
        }

        public double Update(double measurement) => Update(measurement, SampleTimeSeconds);

        /// <summary>Compute a command; disabled holds output. Manual mode tracks measurement without integrating.</summary>
        public double Update(double measurement, double deltaTimeSeconds)
        {
            var error = CalculateError(measurement);
            if (!double.IsFinite(deltaTimeSeconds) || deltaTimeSeconds <= 0)
                throw new ArgumentOutOfRangeException(nameof(deltaTimeSeconds));
            if (!IsEnabled) return Output;
            var integralEnabled = ControlMode == ControlModeEnum.PID || ControlMode == ControlModeEnum.PI;
            var derivativeEnabled = ControlMode == ControlModeEnum.PID || ControlMode == ControlModeEnum.PD;
            var rawDerivative = HasPreviousMeasurement ? (measurement - PreviousMeasurement) / deltaTimeSeconds : 0;
            var alpha = deltaTimeSeconds / (DerivativeFilterTimeSeconds + deltaTimeSeconds);
            var derivative = FilteredMeasurementDerivative * (1 - alpha) + rawDerivative * alpha;
            var direction = ControlDirection == ControlDirectionEnum.Direct ? 1 : -1;
            var baseCommand = OutputBias + ProportionalGain * error - (derivativeEnabled ? direction * DerivativeGain * derivative : 0);
            var increment = integralEnabled ? IntegralGain * error * deltaTimeSeconds : 0;
            var integral = integralEnabled ? Math.Clamp(IntegralTerm + increment, IntegralMinimum, IntegralMaximum) : 0;
            var command = baseCommand + integral;
            // Conditional integration: reject increments that drive the output further into saturation.
            if (integralEnabled && AntiWindupEnabled &&
                ((command > OutputMaximum && increment > 0) || (command < OutputMinimum && increment < 0)))
            {
                integral = Math.Clamp(IntegralTerm, IntegralMinimum, IntegralMaximum);
                command = baseCommand + integral;
            }
            if (ControlMode == ControlModeEnum.Manual) command = ManualOutput;
            if (!double.IsFinite(command) || !double.IsFinite(derivative) || !double.IsFinite(integral))
                throw new ArithmeticException("Controller state overflowed.");
            if (integralEnabled) IntegralTerm = integral;
            FilteredMeasurementDerivative = derivative;
            PreviousMeasurement = measurement;
            HasPreviousMeasurement = true;
            LastError = error;
            Output = Math.Clamp(command, OutputMinimum, OutputMaximum);
            return Output;
        }

        public void Reset()
        {
            ValidateConfiguration();
            IntegralTerm = 0;
            FilteredMeasurementDerivative = 0;
            PreviousMeasurement = 0;
            HasPreviousMeasurement = false;
            LastError = 0;
            Output = Math.Clamp(OutputBias, OutputMinimum, OutputMaximum);
        }

        public override string ToString() => $"{nameof(Controller)}(Name={Name}, Type={ControllerType}, Mode={ControlMode})";
    }
}
