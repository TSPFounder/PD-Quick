#nullable enable

using System;
using System.Collections.Generic;

using Mathematics;

using Documents;
using System.IO;
using System.Reflection.PortableExecutable;

namespace SE_Library
{
    /// <summary>
    /// Represents a control subsystem (e.g., flight controller, ESC).
    /// </summary>
    public sealed class Controller : SE_System
    {
        /// <summary>
        /// Logical type/category of controller.
        /// </summary>
        public enum ControllerTypeEnum
        {
            Flight = 0,
            ElectronicSpeed,
            Other
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="Controller"/> class.
        /// </summary>
        public Controller()
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="Controller"/> class with a name and type.
        /// </summary>
        public Controller(string name, ControllerTypeEnum controllerType)
        {
            Name = name;               // assuming SubSystem exposes Name
            ControllerType = controllerType;
        }

        /// <summary>
        /// Gets or sets the controller type.
        /// </summary>
        public ControllerTypeEnum ControllerType { get; set; } = ControllerTypeEnum.Other;
        public override string ToString() =>
            $"{nameof(Controller)}(Name={Name}, Type={ControllerType})";
    }
}
