using System;

namespace FastNote.Controls;

public sealed class StrokeTimestampEventArgs : EventArgs
{
    public StrokeTimestampEventArgs(Guid strokeId)
    {
        StrokeId = strokeId;
    }

    public Guid StrokeId { get; }
}
