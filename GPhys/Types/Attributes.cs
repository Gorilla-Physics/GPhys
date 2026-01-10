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

    #region Roslyn

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class ExtremelyDeprecatedAttribute : Attribute
    {
        public ExtremelyDeprecatedAttribute()
        { }
    }

    public sealed class IgnoreUnusedAttribute : Attribute
    {
        public IgnoreUnusedAttribute()
        { }
    }

    #endregion Roslyn
}