using Il2Cpp;
using SmartInventoryArrange;
using SmartInventoryArrange.Core;
using UnityEngine;
using Newtonsoft.Json.Linq;
using static SmartInventoryArrange.SettingsVisualStyle;

static void Check(bool ok,string why)
{
    if(!ok)throw new InvalidOperationException(why);
}

var mod=new SmartArrangeMonoMod();
mod.Init(new());mod.OnEnable();
var gui=SettingsRuntime.Gui!;
Check(!SettingsRuntime.RetryLarge,"default off");
Application.isFocused=true;
Event.current=new(){type=EventType.Repaint};
var metrics=JObject.Parse(File.ReadAllText(args[1]));
foreach(string language in new[]{"zh-Hans","en","ru"})
foreach(var (width,height) in new[]{(1280,720),(1920,1080),(2560,1440),(3840,2160)})
{
    gui.Close();
    Screen.width=width;Screen.height=height;
    LocHelper.Code=language;GameLanguage.Refresh();
    GUIStyle.MeasureStyledText=(text,size,bold)=>
    {
        var widths=metrics[language]![bold?"bold":"regular"];
        int unit=widths==null?Math.Min(18,size):1;
        widths??=metrics[language]![unit.ToString()]!;
        return text.Sum(ch=>widths[ch.ToString()] is {} glyph?(float)glyph*size/unit:ch>='\u2e80'?size:size*.55f);
    };
    void Draw()
    {
        GUI.Texts.Clear();GUI.Operations.Clear();gui.Draw();
    }
    gui.Activate(SettingsAction.Defaults);gui.Model.IsOpen=true;
    const SettingsAction retry=SettingsAction.RetryLarge;
    Draw();
    Check(!SettingsRuntime.RetryLarge&&UnifiedSettingsGui.HitBounds(retry).width==0,"hidden on reset");
    gui.Activate(SettingsAction.DefaultOrientation);Draw();
    var hit=UnifiedSettingsGui.HitBounds(retry);
    Check(hit.width>0&&hit.y>UnifiedSettingsGui.Bounds(SettingsAction.DefaultOrientation).y,"nested row");
    Check(GUI.Texts.Contains(UnifiedSettingsGui.RetryCaption),"full caption "+language+width);
    Check(GUI.Texts.Contains(language=="zh-Hans"?"实验":language=="en"?"Experimental":"Эксперимент"),"experiment badge");
    // Route real press/release coordinates through Update, not directly to Activate.
    void Pointer(bool down,bool inside)
    {
        Input.Frame();
        Input.mousePosition=inside
            ?new(hit.x+hit.height/2,Screen.height-hit.y-hit.height/2)
            :new(0,0);
        Input.MouseDown=down;Input.MouseUp=!down;
        gui.Update();
        Input.Frame();
    }
    Pointer(true,true);Pointer(false,false);
    Check(!SettingsRuntime.RetryLarge,"release outside cancels");
    Pointer(true,true);
    Check(!SettingsRuntime.RetryLarge,"press alone does not toggle");
    Pointer(false,true);Draw();
    Check(SettingsRuntime.RetryLarge,"mouse release enables retry "+language+width);
    Pointer(true,true);Pointer(false,true);Draw();
    Check(!SettingsRuntime.RetryLarge,"second click disables retry");
    gui.Activate(retry);
    Check(SettingsRuntime.RetryLarge,"opt in");
    gui.Activate(SettingsAction.DefaultOrientation);Draw();
    Check(SettingsRuntime.RetryLarge&&UnifiedSettingsGui.HitBounds(retry).width==0,"retain while hidden");
    gui.Activate(SettingsAction.DefaultOrientation);
    gui.Activate(retry);
    Check(!SettingsRuntime.RetryLarge,"opt out");
}
var inv=new GameGridInventory(20,16);
for(int i=0;i<5;i++)
    inv.Add(new GameItem{identifier="test_cell",Name="test_cell",uniqueId=i+1,itemTypes=new(){"ENERGY_CELL"},modifiedShape=GridShape.Rect(1,1,3+i,3)});
var tx=InventoryTransaction.Capture(inv);
var cache=new FinalLayoutCache();
BlockSegmentArrangeController.Outcome Run(bool retry,CancellationToken cancel=default)
{
    using var chooser=new BlockSegmentArrangeController(cache){RetryLarge=retry};
    return chooser.Arrange(tx.Problem,tx.OriginalPlacements,tx.SessionContext,true,cancel:cancel,routeGunsToCanonical63:true);
}
var first=Run(false);
Check(!first.ResultCacheHit&&Run(false).ResultCacheHit,"ordinary cache");
try{Run(true,new CancellationToken(true));throw new Exception("ignored cancellation");}
catch(OperationCanceledException){}
var second=Run(true);
Check(!second.ResultCacheHit&&Run(true).ResultCacheHit&&Run(false).ResultCacheHit,"isolated keys and no cancelled publication");
Check(first.SharedWork?.AllowanceNs==350_000_000&&second.SharedWork?.AllowanceNs==350_000_000&&
    Native34Solver.SameLayout(first.Placements,second.Placements),"no retry without exhaustion");
Console.WriteLine("RETRY_LARGE PASS languages=3 sizes=4 visibility toggle reset cancellation cache");
