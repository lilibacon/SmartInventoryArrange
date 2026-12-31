
namespace SmartInventoryArrange.Core;

/// <summary>Default-orientation policy only; native application remains transactional.</summary>
public sealed class BlockSegmentArrangeController : IDisposable
{
    public sealed record Outcome(Placement[] Placements, BlockSegmentChecks.Counts Counts, string Path, bool Accepted,
        bool Restarted, bool ResultCacheHit, string Reason, int Layer, int CandidateCount,
        GunUnlockBound.Proof GunBound, DefaultBlockSegmentGenerator.SearchResult? Search,
        string RankOnlyKey, double GenerationMs,double Tier1Ms,double Tier2Ms,double ReferenceMs,double TotalMs,
        Canonical63Bridge.Result? Reference, bool Applicable, BudgetPlan Budget)
    {
        public string SafetyNetVisualIssue { get; init; } = "";
        public GenerationWork.Trace? SharedWork {get;init;}
        public int UsableCells {get;init;}
        public int AttemptedLayer {get;init;}
        public double Legacy63Ms {get;init;}
        public double? Legacy63SeedMs {get;init;}
        public double? Legacy63SolveMs {get;init;}
        public string? Legacy63SeedKind {get;init;}
        public double CacheLookupMs {get;init;}
    }
    public const int Direct63UsableCellLimit=100;
    public static int UsableCells(LayoutProblem p){int n=0;foreach(bool usable in p.Usable)if(usable)n++;return n;}
    private readonly GlobalArrangeController _nonDefault=new();
    private readonly FinalLayoutCache? _sessionResults;
    public BlockSegmentArrangeController(FinalLayoutCache? sessionResults=null)=>_sessionResults=sessionResults;
    public bool RetryLarge {get;init;}
    // Compare91: only the two lowest occupied boundary rows, no center column.
    private static (bool Hit,bool Recessed) LeftGap(LayoutProblem p,Placement[] places,int height)
    {
        int width=p.Width, bottom=height-1;
        var rows=new byte[2,width];
        void Mark(IEnumerable<Placement> items,byte kind)
        {
            foreach(var a in items)foreach(var c in a.Mask.Cells)
            {
                int row=bottom-a.Y-c.Y;
                if((uint)row<2)rows[row,a.X+c.X]=kind;
            }
        }
        Mark(p.Fixed,2);Mark(places,1);
        bool hit=false, recessed=false;
        for(int row=0;row<2&&row<=bottom;row++)
        {
            bool right=false;
            for(int x=(width+1)/2;x<width;x++)
                if(rows[row,x]==1){right=true;break;}
            if(!right)continue;
            bool previous=false;
            for(int x=0;x<width/2;x++)
            {
                bool empty=rows[row,x]==0&&p.Usable[x,bottom-row];
                if(empty&&previous){hit=true;if(x==1)recessed=true;}
                previous=empty;
            }
        }
        return (hit,recessed);
    }

    public static int LowerBound(LayoutProblem p)
    {
        int area=p.Items.Sum(i=>i.Orientations.Min(o=>o.Mask.Area))+p.Fixed.Sum(a=>a.Mask.Area);
        int available=0,h=0;
        while(h<p.Height&&available<area){for(int x=0;x<p.Width;x++)if(p.Usable[x,h])available++;h++;}
        return p.Fixed.Count==0?h:Math.Max(h,p.Fixed.Max(a=>a.Y+a.Mask.Height));
    }
    public Outcome Arrange(LayoutProblem input,IReadOnlyList<Placement> original,string context,bool defaultOrientation,
        BudgetPlan? work=null,CancellationToken cancel=default,bool cache=true,bool routeGunsToCanonical63=false)
    {
        bool directGun=defaultOrientation&&routeGunsToCanonical63&&GunUnlockBound.HasMovableGun(input);
        bool retry=RetryLarge&&defaultOrientation&&work==null&&!directGun;
        Outcome Solve()
        {
            var first=ArrangeCore(input,original,context,defaultOrientation,work,cancel,directGun);
            if(!retry||first.Path!="fallback-31763")return first;
            bool exhausted=first.Reason=="shared-work-limit"&&first.SharedWork?.ExhaustedAt.Length is >0;
            if(!exhausted&&first.Reason!="search-slice-limit")return first;
            cancel.ThrowIfCancellationRequested();
            var second=ArrangeCore(input,original,context,true,null,cancel,false,4*GenerationWork.AllowanceNs);
            cancel.ThrowIfCancellationRequested();
            return second;
        }
        // Non-default, startup JIT, and explicit laboratory budgets never fill or read the game FIFO.
        if(!defaultOrientation||!cache||work!=null||_sessionResults==null)
            return Solve();
        cancel.ThrowIfCancellationRequested();
        string key=FinalLayoutCache.Key(input,defaultOrientation,retry?FinalLayoutCache.AlgorithmVersion+"/retry4":directGun?FinalLayoutCache.AlgorithmVersion+"/direct-gun-63":FinalLayoutCache.AlgorithmVersion);
        bool hit=_sessionResults.TryGet(key,out long epoch,out var entry);
        if(hit)
        {
            var q=FinalLayoutCache.Detach(entry.Placements);
            int usable=UsableCells(input);
            return new(q,entry.Counts,entry.Path,entry.Accepted,false,true,entry.Reason,entry.Layer,
                entry.Candidates,entry.GunBound,null,entry.RankOnlyKey,0,0,0,0,0,null,true,BudgetPlan.Zero)
            {UsableCells=usable,SafetyNetVisualIssue=entry.SafetyNetVisualIssue,Legacy63SeedKind=entry.SeedKind,
             AttemptedLayer=entry.AttemptedLayer,CacheLookupMs=0};
        }
        var result=Solve();
        cancel.ThrowIfCancellationRequested();
        _sessionResults.Publish(key,epoch,result);
        return result;
    }
    private Outcome ArrangeCore(LayoutProblem input,IReadOnlyList<Placement> original,string context,bool defaultOrientation,
        BudgetPlan? work,CancellationToken cancel,bool directGun,long allowance=GenerationWork.AllowanceNs)
    {
        var budget=work??BudgetPlan.Research(input);
        if(budget.RootSlice<1||budget.MaxRootSlice<budget.RootSlice||budget.Slab<0||budget.Columns<0||
            budget.Compatibility<0||budget.CompatibilityExtension<0||budget.CertifiedColumns<0)
            throw new ArgumentOutOfRangeException(nameof(work));
        if(!defaultOrientation)
        {
            var request=_nonDefault.Begin(input,original,context,false);
            try
            {
                var progress=request.Session.Advance(request.NodeBudget,request.SolutionBatch,cancel);
                if(!progress.Result.Complete)throw new InvalidOperationException("Incomplete non-default result");
                var q=progress.Result.Placements.ToArray();_nonDefault.Complete(request,input,q);
                return new(q,BlockSegmentChecks.Measure(input,q),"legacy-non-default",false,request.Restarted,false,
                    progress.Reason,0,0,new(0,0,0,"off",false),null,"",0,0,0,0,0,null,true,budget);
            }
            catch{_nonDefault.Reset();throw;}
        }
        cancel.ThrowIfCancellationRequested();
        int cells=UsableCells(input);
        if(directGun||cells<=Direct63UsableCellLimit)
        {
            var a=Canonical63Bridge.Run(input,cancel);
            string invalid=BlockSegmentChecks.Validate(input,a.Placements,false);
            var counts=BlockSegmentChecks.Measure(input,a.Placements);
            return new(a.Placements,counts,"direct-31763",false,a.Restarted,false,
                invalid.Length==0?a.Reason:"invalid-direct-31763:"+invalid,0,0,new(0,0,0,"not-run",false),
                null,"",0,0,0,0,0,null,invalid.Length==0,budget)
            {UsableCells=cells,Legacy63SeedKind=a.SeedKind};
        }

        // The ordinary pass and larger containers retain their original stage limits.
        if(allowance==4*GenerationWork.AllowanceNs&&cells is >100 and <=300)
            budget=budget with {Slab=budget.Slab*4,Columns=budget.Columns*4};
        var ledger=new GenerationWork(input.Usable.Length,allowance);
        LayoutProblem? normalized=null;
        LayoutProblem Problem()=>normalized??=CanonicalLegacy.Normalize(input);
        GunUnlockBound.Proof gun=new(0,0,0,"not-completed",true);
        int hmin=0,heightLimit=input.Height,attemptedLayer=0;
        Canonical63Bridge.Result? reference=null;
        BlockSegmentChecks.Counts? oldCounts=null;
        DefaultBlockSegmentGenerator.SearchResult? search=null;
        int count=0;
        bool Certificate(DefaultBlockSegmentGenerator.Candidate c)=>GunUnlockBound.Certifies(c.Counts,hmin,gun.Value);
        bool Pass(DefaultBlockSegmentGenerator.Candidate c)=>oldCounts is { } b&&c.Counts.H<=b.H&&c.Counts.B<=b.B&&c.Counts.E<=b.E&&c.Counts.GunUnlock<=b.GunUnlock;
        void GetReference()
        {
            if(reference!=null)return;
            reference=Canonical63Bridge.Run(input,cancel);
            oldCounts=BlockSegmentChecks.Measure(Problem(),reference.Placements);
            heightLimit=Math.Min(heightLimit,oldCounts.H);
        }
        Outcome Save(Placement[] q,BlockSegmentChecks.Counts c,string path,bool accepted,string reason,int layer,string rankOnlyKey)
        {
            var p=Problem();
            string rejection=accepted?"":BlockSegmentChecks.Validate(p,q,requireConnected:false);
            bool applicable=rejection=="";
            // A geometrically legal canonical 3.17.63 fallback is still applied.
            // Visual issues are telemetry, not admission rules for this path.
            string aesthetic="";
            if(!accepted&&applicable)
            {
                aesthetic=BlockSegmentChecks.Validate(p,q);
                if(!c.AllFreeBottomConnected)
                    aesthetic+=(aesthetic.Length==0?"":";")+"free-space-not-bottom-connected";
            }
            if(!applicable)reason+=";invalid-safety-net:"+rejection;
            var trace=ledger.GetTrace();
            var result=new Outcome(q,c,path,accepted,true,false,reason,layer,count,gun,search,rankOnlyKey,
                0,0,0,0,0,reference,applicable,budget)
                {SafetyNetVisualIssue=aesthetic,SharedWork=trace,UsableCells=cells,AttemptedLayer=attemptedLayer,
                 Legacy63SeedKind=reference?.SeedKind};
            return result;
        }
        Outcome? Admit(DefaultBlockSegmentGenerator.Candidate[] candidates,int layer)
        {
            // Each captured witness prepaid ranking/admission; finish checking
            // fully captured candidates even if a later search step was denied.
            count+=candidates.Length;
            var qualified=candidates.Where(Certificate).ToArray();
            string path="skip-reference",reason="all-hard-lower-bounds";
            if(qualified.Length==0)
            {
                if(candidates.Length==0)return null;
                GetReference();
                qualified=candidates.Where(Pass).ToArray();
                if(qualified.Length==0)return null;
                path="compute-reference";reason="passed-canonical-31763";
            }
            else if(reference!=null)
            {
                // A prior height/stage might already have paid for a reference.
                path="compute-reference";reason="all-hard-lower-bounds-after-reference";
            }
            // Search returns H-first order. Keep a parallel R2-only selection
            // from exactly the same admitted pool for the height-priority audit.
            var best=qualified[0];var rankOnly=best;
            foreach(var candidate in qualified.Skip(1))
            {
                int cmp=BlockSegmentChecks.Compare(candidate.Counts,rankOnly.Counts,true);
                if(cmp<0||cmp==0&&StringComparer.Ordinal.Compare(candidate.Key,rankOnly.Key)<0)rankOnly=candidate;
            }
            if(cells is >100 and <=300)
            {
                var issue=LeftGap(Problem(),best.Placements,best.Counts.H);
                // Do not buy a new reference for an interior notch with a flush left edge.
                if(issue.Hit&&(reference!=null||issue.Recessed))
                {
                    bool paid=reference!=null;
                    GetReference();
                    cancel.ThrowIfCancellationRequested();
                    var q=reference!.Placements;
                    var c=oldCounts!;
                    if(c.E==best.Counts.E&&c.H==best.Counts.H&&c.B==best.Counts.B&&
                       c.GunUnlock<=best.Counts.GunUnlock&&BlockSegmentChecks.Validate(Problem(),q,true)==""&&
                       !LeftGap(Problem(),q,c.H).Hit)
                        return Save(q,c,"prefer-31763",false,paid?"left-reuse":"left-lazy",layer,rankOnly.Key);
                }
            }
            return Save(best.Placements,best.Counts,path,true,reason,layer,rankOnly.Key);
        }
        try
        {
            long setup=50_000+60L*input.Usable.Length+1000L*(input.Items.Count+input.Fixed.Count);
            foreach(var item in input.Items)foreach(var o in item.Orientations)setup+=220L*o.Mask.Area+800;
            ledger.Debit(WorkStage.Setup,setup);
            var p=Problem();
            ledger.Debit(WorkStage.Admission,50_000+350L*p.Usable.Length+650L*(p.Items.Count+p.Fixed.Count));
            ledger.Debit(WorkStage.Proof,250L*p.Usable.Length+250L*p.Items.Count);
            hmin=LowerBound(p);gun=GunUnlockBound.Analyze(p,ledger);
            if(budget.MaxHeights>0&&(budget.Slab>0||budget.Columns>0))
            {
            attemptedLayer=1;
            using var generator=new DefaultBlockSegmentGenerator(p,budget,cancel,ledger);
            long irregular=p.Items.Where(i=>i.Orientations[0].Mask.Area!=i.Orientations[0].Mask.Width*i.Orientations[0].Mask.Height)
                .Sum(i=>(long)i.Area);
            long material=Math.Max(1,p.Items.Sum(i=>(long)i.Area));
            long slabPercent=Math.Max(8,44-76*irregular/material);
            long slabLeft=budget.Slab,columnLeft=budget.Columns,lastWork=0;
            for(int h=hmin;h<=heightLimit&&h-hmin<budget.MaxHeights;h++)
            {
                cancel.ThrowIfCancellationRequested();
                // Leave some work for a taller H only while it can still pass.
                // Shape order within each height is unchanged; the ledger, not
                // milliseconds elapsed, supplies both layers and all roots.
                long start=ledger.Used;
                long heightShare=h<heightLimit&&h-hmin+1<budget.MaxHeights?ledger.Remaining*88/100:ledger.Remaining;
                long slabShare=columnLeft<=0?heightShare:heightShare*slabPercent/100;
                // At the smallest height, give both layers first refusal. There
                // is never a taller-tier-1 result ahead of a shorter-tier-2 trial.
                if(slabLeft>0)
                {
                    attemptedLayer=1;

                    search=generator.Search(h,slabLeft,false,Certificate,quotaNs:slabShare);
                    slabLeft-=search.Work-lastWork;lastWork=search.Work;
                    var result=Admit(search.Candidates,1);if(result!=null)return result;
                    if(ledger.Exhausted)break;
                    // A deep column rescue on a wide page needs repeated types to amortize branching.
                    if(!RetryLarge&&work==null&&cells is >100 and <=300&&p.Width>=2*p.Height&&
                       h==hmin&&count==0&&
                       3L*p.Items.Select(it=>it.ItemId).Distinct(StringComparer.Ordinal).Count()>=2L*p.Items.Count)break;
                    generator.Retain(_=>false);
                }
                if(columnLeft>0&&h<=heightLimit)
                {
                    attemptedLayer=2;
                    generator.Expand();
                    long spent=ledger.Used-start;
                    long left=Math.Max(0,(h>=heightLimit?ledger.Remaining:heightShare-spent));
                    search=generator.Search(h,columnLeft,true,Certificate,quotaNs:left);
                    columnLeft-=search.Work-lastWork;lastWork=search.Work;
                    var result=Admit(search.Candidates,2);if(result!=null)return result;
                    if(ledger.Exhausted)break;
                    generator.Retain(_=>false);
                    // Expansion only widens layer 2. Restore the same mini-review
                    // library before layer 1 of a subsequent height.
                    generator.ReturnToSlabs();
                }
                if(slabLeft<=0&&columnLeft<=0)break;
            }
            }
        }
        catch(GenerationWork.Exhaustion){/* No partially built object or witness is applied. */}
        GetReference();
        return Save(reference!.Placements.ToArray(),oldCounts!,"fallback-31763",false,
            ledger.Exhausted?"shared-work-limit":count>0?"hard-conditions-failed":search==null?"zero-generator-allowance":
                search.BudgetHit||search.WorkLimitHit?"search-slice-limit":"no-complete-witness",0,"");
    }
    public void Dispose()=>_nonDefault.Dispose();
}

