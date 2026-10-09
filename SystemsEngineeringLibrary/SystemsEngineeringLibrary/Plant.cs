#nullable enable
using System;

namespace SE_Library
{
    /// <summary>
    /// A controllable system with a single-input, single-output first-order model:
    /// tau * dy/dt + y = gain * u + output bias + disturbance.
    /// Time is in seconds; signal units are specified by InputUnits and OutputUnits.
    /// More detailed physical models can override the simulation methods.
    /// </summary>
    public class Plant : SE_System
    {
        public double Gain { get; set; } = 1;
        public double TimeConstantSeconds { get; set; } = 1;
        public string InputUnits { get; set; } = "";
        public string OutputUnits { get; set; } = "";
        public double InputMinimum { get; set; } = -double.MaxValue;
        public double InputMaximum { get; set; } = double.MaxValue;
        public double OutputMinimum { get; set; } = -double.MaxValue;
        public double OutputMaximum { get; set; } = double.MaxValue;
        public double OutputBias { get; set; }
        /// <summary>Additive disturbance in output units.</summary>
        public double Disturbance { get; set; }
        public double InitialOutput { get; set; }
        /// <summary>Current simulation state, also saved with the plant.</summary>
        public double Output { get; set; }
        public double SampleTimeSeconds { get; set; } = 0.01;
        public bool IsEnabled { get; set; } = true;

        public void ValidateConfiguration()
        {
            foreach (var value in new[] { Gain, TimeConstantSeconds, InputMinimum, InputMaximum,
                OutputMinimum, OutputMaximum, OutputBias, Disturbance, InitialOutput, Output, SampleTimeSeconds })
                if (!double.IsFinite(value)) throw new ArgumentException("Plant values must be finite.");
            if (TimeConstantSeconds <= 0 || SampleTimeSeconds <= 0)
                throw new ArgumentException("Time constant and sample time must be positive.");
            if (InputMinimum > InputMaximum || OutputMinimum > OutputMaximum)
                throw new ArgumentException("Minimum limits must not exceed maximum limits.");
        }

        public virtual double CalculateSteadyStateOutput(double input)
        {
            ValidateConfiguration();
            if (!double.IsFinite(input)) throw new ArgumentOutOfRangeException(nameof(input));
            var target = Gain * Math.Clamp(input, InputMinimum, InputMaximum) + OutputBias + Disturbance;
            if (!double.IsFinite(target)) throw new ArithmeticException("Plant output overflowed.");
            return Math.Clamp(target, OutputMinimum, OutputMaximum);
        }

        /// <summary>Unconstrained derivative at the current state; output limits are applied by Step.</summary>
        public virtual double CalculateDerivative(double input)
        {
            ValidateConfiguration();
            if (!double.IsFinite(input)) throw new ArgumentOutOfRangeException(nameof(input));
            var derivative = (Gain * Math.Clamp(input, InputMinimum, InputMaximum) + OutputBias + Disturbance - Output) / TimeConstantSeconds;
            if (!double.IsFinite(derivative)) throw new ArithmeticException("Plant derivative overflowed.");
            return derivative;
        }

        public double Step(double input) => Step(input, SampleTimeSeconds);

        /// <summary>Exact first-order step for a constant input over the timestep, with output saturation.</summary>
        public virtual double Step(double input, double deltaTimeSeconds)
        {
            ValidateConfiguration();
            if (!double.IsFinite(input)) throw new ArgumentOutOfRangeException(nameof(input));
            if (!double.IsFinite(deltaTimeSeconds) || deltaTimeSeconds <= 0)
                throw new ArgumentOutOfRangeException(nameof(deltaTimeSeconds));
            if (!IsEnabled) return Output;
            var target = Gain * Math.Clamp(input, InputMinimum, InputMaximum) + OutputBias + Disturbance;
            var decay = Math.Exp(-deltaTimeSeconds / TimeConstantSeconds);
            var next = Output * decay + target * (1 - decay);
            if (!double.IsFinite(next)) throw new ArithmeticException("Plant state overflowed.");
            Output = Math.Clamp(next, OutputMinimum, OutputMaximum);
            return Output;
        }

        public virtual void Reset()
        {
            ValidateConfiguration();
            Output = Math.Clamp(InitialOutput, OutputMinimum, OutputMaximum);
        }
    }
}
