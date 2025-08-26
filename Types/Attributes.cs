using System;

namespace GPhys.Types
{
    #region Cosmetic

    [System.AttributeUsage(AttributeTargets.All, Inherited = false, AllowMultiple = false)]
    sealed class UnusedAttribute : Attribute
    {
        public UnusedAttribute() { }
    }

    #endregion
}
