namespace SmartInventoryArrange.Core;

// A detached decision only. The controller still owns ordering, validation,
// live transactions and the continuation (if the native engine is selected).
internal readonly record struct FastPackRoute(LayoutResult? Layout,bool Layered,string Reason)
{
    internal static FastPackRoute Select(LayoutProblem problem,bool defaultOrientation,
        bool afterInsert,bool longer,CancellationToken cancel,FastPack.Crew? crew=null)
    {
        cancel.ThrowIfCancellationRequested();
        if(!defaultOrientation)return new(null,false,"orientation");
        if(!FastPack.Supports(problem))return Legacy(problem,afterInsert,"unsupported");
        var candidate=FastPack.Best(problem,cancel:cancel,longer:longer,crew:crew);
        cancel.ThrowIfCancellationRequested();
        return Admit(problem,afterInsert,candidate.Result,candidate.GunBound);
    }

    internal static FastPackRoute Admit(LayoutProblem problem,bool afterInsert,
        Placement[]? placements,int gunBound)
    {
        if(placements==null)return Legacy(problem,afterInsert,"no-layout");
        if(!Native34Solver.ValidateLayout(problem,placements))return Legacy(problem,afterInsert,"geometry");
        // A split ItemId is legal: measure without requiring connectivity.
        var counts=BlockSegmentChecks.Measure(problem,placements);
        if(counts.GunUnlock>gunBound)return Legacy(problem,afterInsert,"gun-bound");
        return new(new LayoutResult(true,placements,default,false,false,TimeSpan.Zero,counts.E,0),false,"none");
    }

    private static FastPackRoute Legacy(LayoutProblem p,bool afterInsert,string reason)
    {
        // Original routes differ for pinned inventories and movable guns.
        bool layered=afterInsert
            ? p.Fixed.Count==0&&!GunUnlockBound.HasMovableGun(p)
            : p.Fixed.Count==0||GunUnlockBound.HasMovableGun(p);
        return new(null,layered,reason);
    }
}
