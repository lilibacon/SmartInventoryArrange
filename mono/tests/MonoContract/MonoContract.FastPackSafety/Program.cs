using System.Diagnostics;
using SmartInventoryArrange.Core;

static void Check(bool ok,string name)
{
    if(!ok)throw new InvalidOperationException(name);
}

static ShapeMask Rect(int w,int h)=>new(from y in Enumerable.Range(0,h)
    from x in Enumerable.Range(0,w) select new Cell(x,y));

static LayoutItem Piece(int id,string kind,ShapeMask mask,int x=0,int y=0,int pose=0,bool gun=false)
{
    var poses=new List<Orientation>();
    for(int i=0;i<(gun?4:1);i++)
    {
        poses.Add(new Orientation(i,mask,mask.Width>mask.Height));
        mask=mask.Rotate90().Rotate90().Rotate90();
    }
    return new LayoutItem{StableId=$"p{id:D2}",ItemId=kind,PrimaryCategory=gun?"WEAPON":"SYNTHETIC",
        Categories=gun?new[]{"WEAPON","FIREARM"}:new[]{"SYNTHETIC"},Orientations=poses,
        OriginalX=x,OriginalY=y,OriginalOrientation=pose,OriginalMask=poses[pose].Mask};
}

static LayoutProblem Box(int w,int h,params LayoutItem[] items)
{
    var usable=new bool[w,h];
    for(int y=0;y<h;y++)for(int x=0;x<w;x++)usable[x,y]=true;
    return new LayoutProblem{Width=w,Height=h,Items=items,Usable=usable};
}

static Placement[] Original(LayoutProblem p)=>p.Items.Select(i=>new Placement(i.StableId,
    i.OriginalX,i.OriginalY,i.OriginalOrientation,i.OriginalMask!,i.PrimaryCategory,
    i.Orientations[i.OriginalOrientation].Rotated)).ToArray();

static void Miss(FastPackRoute route,string why,bool layered)=>
    Check(route.Layout==null&&route.Reason==why&&route.Layered==layered,why);

var pair=Box(3,1,Piece(0,"A",Rect(1,1)),Piece(1,"A",Rect(1,1),2));
Miss(FastPackRoute.Select(pair,false,false,true,default),"orientation",false);
Miss(FastPackRoute.Select(Box(63,1,Piece(0,"A",Rect(1,1))),true,false,false,default),"unsupported",true);
Miss(FastPackRoute.Admit(pair,false,null,0),"no-layout",true);
var overlap=Original(pair);
overlap[1]=overlap[1] with{X=0};
Miss(FastPackRoute.Admit(pair,false,overlap,0),"geometry",true);
Check(FastPackRoute.Admit(pair,false,Original(pair),0).Layout!=null,"disconnected groups permitted");
var oneGun=Box(3,3,Piece(0,"G",Rect(1,2),gun:true));
Miss(FastPackRoute.Admit(oneGun,true,Original(oneGun),0),"gun-bound",false);
Check(FastPackRoute.Admit(oneGun,false,Original(oneGun),1).Layout!=null,"bound inclusive");
foreach(bool longer in new[]{false,true})
{
    var expected=FastPack.Best(pair,longer:longer);
    var selected=FastPackRoute.Select(pair,true,longer,longer,default);
    Check(selected.Layout!=null&&!selected.Layered&&selected.Reason=="none"&&
        Native34Solver.SameLayout(selected.Layout.Placements,expected.Result!),"longer="+longer);
    try
    {
        FastPackRoute.Select(pair,true,false,longer,new CancellationToken(true));
        throw new Exception("cancelled search fell back");
    }
    catch(OperationCanceledException){}
}

// Regression: seven identical stepped shapes and eight rectangles.
// The last two 1x3 pieces have the same kind. No original names or data files.
var step=new ShapeMask(Rect(7,2).Cells.Concat(new[]{new Cell(0,2),new Cell(1,2),new Cell(2,2)}));
var parts=new List<LayoutItem>();
foreach(var (x,y,o) in new[]{(3,2,0),(6,6,0),(0,0,0),(1,3,1),(14,0,3),(9,7,2),(6,3,2)})
    parts.Add(Piece(parts.Count,"G",step,x,y,o,true));
foreach(var (kind,w,h,x,y) in new[]{("A",2,3,11,0),("B",2,3,13,4),("C",3,2,8,0),("D",2,3,4,5),
    ("E",2,2,4,8),("F",1,3,16,7),("F",1,3,0,4),("H",1,2,3,5)})
    parts.Add(Piece(parts.Count,kind,Rect(w,h),x,y));
var tight=Box(17,10,parts.ToArray());
var seed=Original(tight);
Check(Native34Solver.ValidateLayout(tight,seed),"original geometry");
var watch=Stopwatch.StartNew();
var probe=Task.Run(()=>FastPackRoute.Select(tight,true,false,false,default));
Check(probe.Wait(TimeSpan.FromSeconds(2)),"search did not terminate");
watch.Stop();
Miss(probe.Result,"no-layout",true);
using var old=new BlockSegmentArrangeController();
var fallback=old.Arrange(tight,seed,"synthetic",true,routeGunsToCanonical63:true);
Check(fallback.Applicable&&Native34Solver.ValidateLayout(tight,fallback.Placements),"legacy recovery");
Miss(FastPackRoute.Select(tight,true,true,false,default),"no-layout",false);
// The player can mirror a held item, so one kind may come in two outlines.
static ShapeMask Mirror(ShapeMask m)=>new(m.Cells.Select(c=>new Cell(m.Width-1-c.X,c.Y)));
var bent=new ShapeMask(Rect(4,1).Cells.Append(new Cell(0,1)));
var mixed=new List<LayoutItem>();
for(int i=0;i<4;i++)mixed.Add(Piece(i,"G",i%2==0?bent:Mirror(bent),gun:true));
for(int i=4;i<8;i++)mixed.Add(Piece(i,"L",i%2==0?bent:Mirror(bent)));
var mirrored=Box(12,12,mixed.ToArray());
var both=FastPackRoute.Select(mirrored,true,false,false,default);
Check(both.Layout!=null&&Native34Solver.ValidateLayout(mirrored,both.Layout.Placements),"mirrored items of one kind: "+both.Reason);

// Helpers only save time: none, late, or sent away in the middle, the layout is the same.
foreach(int helpers in new[]{1,3,7})
{
    var crew=new FastPack.Crew();
    var work=Enumerable.Range(0,helpers).Select(i=>Task.Run(()=>{Thread.Sleep(i*5);crew.Help();})).ToArray();
    if(helpers==3)_=Task.Run(()=>{Thread.Sleep(8);crew.Close();});
    var route=FastPackRoute.Select(mirrored,true,false,true,default,crew);
    Check(route.Layout!=null&&Native34Solver.SameLayout(route.Layout.Placements,
        FastPackRoute.Select(mirrored,true,false,true,default).Layout!.Placements),"helpers="+helpers);
    Check(Task.WaitAll(work,2000),"helpers left");
}
var unused=new FastPack.Crew();var waiting=Task.Run(()=>unused.Help());unused.Close();
Check(waiting.Wait(1000),"helper of an unused crew left");
Console.WriteLine($"FASTPACK PASS mirrored=True helpers=1,3,7 fallback=orientation,unsupported,no-layout,geometry,gun-bound cancel=2 modes=2 split=True hangMs={watch.Elapsed.TotalMilliseconds:F2} legacy={fallback.Path}");
