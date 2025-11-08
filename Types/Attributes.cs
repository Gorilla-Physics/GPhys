using System;

namespace GPhys.Types
{
    #region Cosmetic

    [System.AttributeUsage(AttributeTargets.All, Inherited = false, AllowMultiple = false)]
    internal sealed class UnusedAttribute : Attribute
    {
        public UnusedAttribute()
        { }
    }

    #endregion Cosmetic
}