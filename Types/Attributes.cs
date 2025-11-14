using System;

namespace GPhys.Types
{
    #region Cosmetic

    [System.AttributeUsage(AttributeTargets.All, Inherited = false, AllowMultiple = false)]
    public sealed class UnusedAttribute : Attribute
    {
        public UnusedAttribute()
        { }
    }

    #endregion Cosmetic
}