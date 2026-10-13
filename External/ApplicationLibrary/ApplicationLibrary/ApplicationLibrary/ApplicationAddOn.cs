using System;
using System.Collections.Generic;
using System.Text;

namespace Applications
{
    public class ApplicationAddOn : ApplicationClass
    {
        public string Description { get; set; } = string.Empty;

        public string Publisher { get; set; } = string.Empty;

        public string Category { get; set; } = string.Empty;

        public string MinimumHostVersion { get; set; } = string.Empty;

        public bool IsEnabled { get; private set; }

        public ApplicationAddOn()
        {
        }

        public void Enable()
        {
            if (IsEnabled)
            {
                return;
            }

            IsEnabled = true;
            OnEnabled();
        }

        public void Disable()
        {
            if (!IsEnabled)
            {
                return;
            }

            IsEnabled = false;
            OnDisabled();
        }

        public virtual void Initialize()
        {
            // Override in derived classes to setup resources, hook events, etc.
        }

        protected virtual void OnEnabled()
        {
            // Lifecycle hook triggered when the add-on is enabled
        }

        protected virtual void OnDisabled()
        {
            // Lifecycle hook triggered when the add-on is disabled
        }
    }
}
