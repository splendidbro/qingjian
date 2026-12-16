using System;
using System.Runtime.Serialization;

namespace Qingjian
{
    [DataContract]
    public sealed class CombinationState
    {
        [DataMember] public bool Open;
        [DataMember] public bool Pinned = true;
        [DataMember] public bool EdgeHide;
        [DataMember] public string SelectedId = "";
        [DataMember] public string Filter = "all";
        [DataMember] public double X = 180, Y = 120, Width = 760, Height = 540;
        [OnDeserializing] void Defaults(StreamingContext context)
        { Pinned = true; EdgeHide = false; SelectedId = ""; Filter = "all"; X = 180; Y = 120; Width = 760; Height = 540; }
        public void Normalize()
        {
            SelectedId = SelectedId ?? "";
            if (Filter != "all" && Filter != "note" && Filter != "todo" && (Filter == null || !Filter.StartsWith("cat:") || Filter.Length <= 4)) Filter = "all";
            X = Finite(X) ? X : 180; Y = Finite(Y) ? Y : 120;
            Width = Finite(Width) ? Math.Max(640, Math.Min(1600, Width)) : 760;
            Height = Finite(Height) ? Math.Max(360, Math.Min(1200, Height)) : 540;
        }
        static bool Finite(double value) { return !double.IsNaN(value) && !double.IsInfinity(value); }
    }
}
