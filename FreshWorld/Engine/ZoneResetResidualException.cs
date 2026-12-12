using System;
using System.Collections.Generic;

namespace FreshWorld.Engine;

/// <summary>A full-zone deletion was confined to these sectors. Generation has not been released.</summary>
internal sealed class ZoneResetResidualException : InvalidOperationException
{
    internal ResetZones Owner { get; }
    internal IReadOnlyCollection<Vector2s> Zones { get; }

    internal ZoneResetResidualException(ResetZones owner, IReadOnlyCollection<Vector2s> zones, Exception cause)
        : base(cause.Message, cause)
    {
        Owner = owner;
        Zones = zones;
    }
}
