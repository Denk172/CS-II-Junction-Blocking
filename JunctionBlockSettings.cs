using Unity.Entities;

namespace JunctionBlockingUI
{
    /// <summary>
    /// Nastavení blokování pro jednotlivou křižovatku (NetNode).
    /// Režimy:
    /// - Global (0): používá se JunctionBlocking.ModState.AllowAllJunctions
    /// - Allow (1): explicitně povolit blokování na této křižovatce
    /// - Forbid (2): explicitně zakázat blokování (křižovatka musí zůstat volná)
    /// </summary>
    public struct JunctionBlockSettings : IComponentData, IQueryTypeParameter
    {
        public byte Mode;      // 0=Global, 1=Allow, 2=Forbid
        public byte Priority;  // pro budoucí rozšíření
    }

    public enum JunctionBlockMode : byte
    {
        Global = 0,
        Allow = 1,
        Forbid = 2
    }
}