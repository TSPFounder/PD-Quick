#nullable enable

using System;
using System.Collections.Generic;

using Mathematics;
using CAD;
using Documents;
using System.IO;
using System.Reflection.PortableExecutable;

namespace SE_Library
{
    /// <summary>
    /// Represents a physical plant / system to be modeled or controlled.
    /// Inherits common system behavior from <see cref="SE_System"/>.
    /// </summary>
    public class Plant : SE_System
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="Plant"/> class.
        /// </summary>
        public Plant()
        {
        }
    }
}

