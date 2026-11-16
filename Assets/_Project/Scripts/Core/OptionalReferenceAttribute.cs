using System;

namespace Sightless.Core
{
    /// <summary>
    /// Marks a serialized <see cref="UnityEngine.Object"/> field that may legitimately stay empty in
    /// a scene (the component falls back to something else). The sandbox scene reference test skips
    /// these; every other Sightless reference field must be assigned.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class OptionalReferenceAttribute : Attribute
    {
    }
}
