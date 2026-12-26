using Il2Cpp;
using MelonLoader;
using SmartInventoryArrange;
using UnityEngine;
using System.Reflection;
var mod=new SmartArrangeMonoMod();mod.Init(new());mod.OnEnable();
MonoLog.Logger=new ModLog();
SettingsRuntime.SetNotifications(true);
Application.isFocused=true;Event.current=new(){type=EventType.Repaint};
var grid=new GameGridInventory();
var window=new PixelWindow{Visible=true,childElement=grid};
var attempt=SmartInsertFeedback.Queue(new(grid,"Fixture",window,grid),SmartArrangeMod.Lifecycle.Generation);
SmartInsertFeedback.Failed(attempt,true);
var arrange=ArrangeFeedback.Begin();ArrangeFeedback.Finish(arrange,ArrangeOutcome.Failed);
window.handler.gameObject=null!;

void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
var driver=new SmartSettingsDriver();
var repaint=(Action)typeof(SmartSettingsDriver).GetMethod("OnGUI",BindingFlags.Instance|BindingFlags.NonPublic)!
    .CreateDelegate(typeof(Action),driver);
void Repeat(){for(int i=0;i<9000;i++)repaint();}
int Errors(string id)=>MelonLogger.Lines.Count(x=>x.Contains("SIA_GUI_ERROR source="+id));
Repeat();
Check(ReferenceEquals(attempt,SmartInsertFeedback.Completed)&&SmartInsertStatusGui.LastBounds.width>0,"stale window masks arrange");
SmartInsertFeedback.Cancel();ArrangeFeedback.ResetTransient();
var queue=(Queue<string>)typeof(GroupPlacementGuard).GetField("Safety",BindingFlags.NonPublic|BindingFlags.Static)!.GetValue(null)!;
queue.Enqueue(null!);
Repeat();
Check(Errors("Group")==1&&queue.Count==0,"bad text not retired");
int draws=0;
GUIStyle.MeasureText=(s,i)=>{draws++;throw new NullReferenceException();};
void FailArrange(){var id=ArrangeFeedback.Begin();ArrangeFeedback.Finish(id,ArrangeOutcome.Failed);}
FailArrange();
var depth=GUI.depth;
Repeat();
Check(draws==1&&Errors("Arrange")==1&&GUI.depth==depth,"arrange draw retried");
GUIStyle.MeasureText=null;
FailArrange();repaint();
Check(SmartInsertStatusGui.LastBounds.width>0,"new arrange suppressed");
ArrangeFeedback.ResetTransient();
GUIStyle.MeasureText=(s,i)=>{draws++;throw new NullReferenceException();};
var gui=SettingsRuntime.Gui!;
gui.Model.IsOpen=true;
Repeat();
Check(!gui.Model.IsOpen&&Errors("Settings")==1,"settings retried");
GUIStyle.MeasureText=null;
gui.Model.IsOpen=true;repaint();
Check(gui.Model.IsOpen&&Errors("Settings")==1,"settings reopen failed");
gui.Close();
var catalog=NamedTabCatalog.Default;
foreach(var name in new[]{"安保物品","安保用品"})
{
    var query=catalog.Parse(name);
    Check(query.Match("fixture",new[]{"SECURITY_SUPPLY"})==1,"security category");
    Check(query.Match("fixture",new[]{"FOOD"})==0,"unrelated category");
}
Console.WriteLine("PASS stale window, text, draw, settings: 9000 repaints each; recovery and security alias");
