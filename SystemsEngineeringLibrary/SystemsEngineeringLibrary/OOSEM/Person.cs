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
    /// Represents a person (stakeholder or adversary) in a mission / system context.
    /// </summary>
    public class Person
    {
        // -----------------------------
        // Enums
        // -----------------------------

        public enum PersonTypeEnum
        {
            Stakeholder = 0,
            Contact
        }

        // -----------------------------
        // Constructors
        // -----------------------------

        public Person()
        {
           Roles = new List<Role>();
        }

        public Person(string firstName, string lastName, string? userName = null, string? id = null)
            : this()
        {
            FirstName = firstName;
            LastName = lastName;
            UserName = userName ?? string.Empty;
            ID = id ?? string.Empty;
        }

        // -----------------------------
        // Identification
        // -----------------------------

        /// <summary>
        /// First name.
        /// </summary>
        public string FirstName { get; set; } = string.Empty;

        /// <summary>
        /// Last name.
        /// </summary>
        public string LastName { get; set; } = string.Empty;

        /// <summary>
        /// Username / account identifier.
        /// </summary>
        public string UserName { get; set; } = string.Empty;

        /// <summary>
        /// Unique ID.
        /// </summary>
        public string ID { get; set; } = string.Empty;

        /// <summary>
        /// Convenient full name (First + Last).
        /// </summary>
        public string FullName => $"{FirstName} {LastName}".Trim();

        // -----------------------------
        // Definition
        // -----------------------------

        /// <summary>
        /// True if this person is considered an adversary.
        /// </summary>
        public bool IsAdversary { get; set; }

        

        /// <summary>
        /// Description, notes, or role summary.
        /// </summary>
        public string Description { get; set; } = string.Empty;

        // -----------------------------
        // Data
        // -----------------------------

        /// <summary>
        /// Current position of the person (e.g., in some scenario coordinate system).
        /// </summary>
        public Point MyPosition { get; set; } = new Point();

        // -----------------------------
        // Owned & Owning objects
        // -----------------------------
        
        /// <summary>
        /// Primary role for the person, if any.
        /// </summary>
        public Role? Role { get; set; }

        /// <summary>
        /// All roles associated with the person.
        /// </summary>
        public List<Role> Roles { get; }

        /// <summary>
        /// Viewpoint associated with this person (e.g., for scenario modeling).
        /// </summary>
        //public ViewPoint? MyViewPoint { get; set; }

        // -----------------------------
        // Convenience helpers
        // -----------------------------

        /// <summary>
        /// Adds a role to the person.
        /// </summary>
        public void AddRole(Role role)
        {
            if (role == null) throw new ArgumentNullException(nameof(role));
            Roles.Add(role);
        }

        /// <summary>
        /// Removes a role from the person.
        /// </summary>
        public bool RemoveRole(Role role)
        {
            if (role == null) throw new ArgumentNullException(nameof(role));
            return Roles.Remove(role);
        }
         
        public override string ToString() =>
            $"{FullName} (UserName={UserName})";
    }
}

