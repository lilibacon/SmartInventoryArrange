using UnityEngine;
namespace SmartInventoryArrange;

// Fixed, draw-only screen overlay. No native title reflection, geometry scans,
// rotation, generated textures or solver work. Interactive introductions and
// release notes share this frame with ordinary, non-interactive notices.
internal static class SmartInsertStatusGui
{
    private static long _serial,_watermark;
    private enum Source { Surface, Group, Hint, Insert, Arrange, Facility, SettingsTip, OrientationTip, Release }
    private static Source _source;
    private static long _badInsert,_badArrange;
    private static bool _surfaceFailed;

    // Keep only scalar tokens: a display failure must never cancel or retain an inventory transaction.
    private static void DropFailedNotice(Exception error)
    {
        LastBounds=default;
        switch(_source)
        {
            case Source.Group: GroupPlacementGuard.DiscardNotice();break;
            case Source.Hint: InputRecovery.ClearHint();break;
            case Source.Insert:
                _badInsert=(SmartInsertFeedback.Current??SmartInsertFeedback.Completed)?.DisplayOrder??0;
                break;
            case Source.Arrange: _badArrange=ArrangeFeedback.DisplayOrder;break;
            case Source.Facility: SmartInsertFeedback.ClearFacilityFailure();break;
            case Source.SettingsTip: SettingsIntro.ResetTransient();break;
            case Source.OrientationTip: OrientationIntro.ResetTransient();break;
            case Source.Release: ReleaseNotice.Cancel();break;
            default: _surfaceFailed=true;break;
        }
        _label=_closeLabel=null;
        SettingsRuntime.LogGuiFailure(_source.ToString(),error);
    }
    internal static long NewOrder()=>++_serial;
    internal static string SelectText(double now)
    {
        _source=Source.Surface;
        if(_surfaceFailed||!SmartArrangeMod.Lifecycle.Enabled||!Application.isFocused||SettingsRuntime.Gui?.Model.IsOpen==true)return "";
        _source=Source.Group;
        string notice=GroupPlacementGuard.Notice(now);if(notice.Length!=0)return notice;
        _source=Source.Hint;
        var inputHint=InputRecovery.Hint(now);if(inputHint.Length!=0)return inputHint;
        _source=Source.Insert;
        var insert=SmartInsertFeedback.Current??SmartInsertFeedback.Completed;
        bool hasInsert=insert!=null&&insert.DisplayOrder!=_badInsert&&SettingsRuntime.ShowSmartInsertStatus&&SmartInsertFeedback.Visible(insert);
        _source=Source.Arrange;
        bool hasArrange=ArrangeFeedback.DisplayOrder!=_badArrange&&
            (SettingsRuntime.ShowArrangeNotifications||ArrangeFeedback.ExplicitUndoNotice||ArrangeFeedback.ExplicitPlacementNotice);
        long io=hasInsert?insert!.DisplayOrder:0,ao=hasArrange?ArrangeFeedback.DisplayOrder:0;
        bool ir=hasInsert&&SmartInsertFeedback.Current!=null,ar=hasArrange&&ArrangeFeedback.Running;
        bool useInsert=ir!=ar?ir:io>ao;
        long order=useInsert?io:ao;
        _source=Source.Facility;
        if(SmartInsertFeedback.FacilityFailureText(now) is {} failure&&failure.Order>=Math.Max(_watermark,order))
        {_watermark=failure.Order;return failure.Text;}
        if(order==0||order<_watermark)return "";
        _watermark=order;
        _source=useInsert?Source.Insert:Source.Arrange;
        string text=useInsert?SmartInsertFeedback.StatusText(now):ArrangeFeedback.OverlayText(now);
        if(text.Length==0)return "";
        if(useInsert&&(insert?.Routing==true||insert?.NamedRoutingResult==true))
            return GameLanguage.Russian?"Выбор вкладки · "+text:GameLanguage.Text("选页 · ","Storage tabs · ")+text;
        return GameLanguage.Text(useInsert?"腾位 · ":"排列 · ",useInsert?"Make room · ":"Arrange · ")+text;
    }
    private static GUIStyle? _label,_closeLabel;
    internal static Rect LastBounds {get;private set;}
    internal static void Draw()
    {
        LastBounds=default;
        if(_surfaceFailed)return;
        _source=Source.Surface;
        try{DrawFrame();}
        catch(Exception ex) when(SettingsRuntime.GuiFault(ex)){DropFailedNotice(ex);}
    }
    private static void DrawFrame()
    {
        if(Event.current?.type!=EventType.Repaint)return;
        double now=SmartInsertFeedback.Now;
        string text=SelectText(now);bool introduction=false,settingsIntroduction=false,release=false;
        if(text.Length>0){OrientationIntro.Preempt();SettingsIntro.Preempt();ReleaseNotice.Suspend();}
        else
        {
            _source=Source.SettingsTip;
            text=SettingsIntro.TryGetText(now);settingsIntroduction=text.Length>0;
            if(!settingsIntroduction){_source=Source.OrientationTip;text=OrientationIntro.TryGetText(now);}
            if(text.Length>0)ReleaseNotice.Suspend();
            else{_source=Source.Release;text=ReleaseNotice.TryGetText(now);release=text.Length>0;}
            introduction=text.Length>0;
        }
        if(text.Length==0)return;
        bool enabled=GUI.enabled;var matrix=GUI.matrix;int depth=GUI.depth;var color=GUI.color;var content=GUI.contentColor;
        try
        {
            _label??=new GUIStyle(GUI.skin.label){wordWrap=true,fontSize=16,alignment=TextAnchor.MiddleLeft};
            float width=Math.Max(1,Math.Min(570,Screen.width-20));
            float textWidth=Math.Max(1,width-24);
            float height=introduction?IntroNoticeVisual.Measure(text,width,Screen.height-20,settingsIntroduction,release)
                :Math.Max(1,Math.Min(Math.Max(44,_label.CalcHeight(new GUIContent(text),textWidth)+16),Screen.height-20));
            var rect=new Rect((Screen.width-width)/2,Math.Min(24,Math.Max(0,Screen.height-height)),width,height);
            GUI.enabled=true;GUI.matrix=Matrix4x4.identity;GUI.depth=-20000;GUI.contentColor=Color.white;
            GUI.color=new(.30f,.40f,.45f,1);GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color=new(.09f,.11f,.13f,1);GUI.DrawTexture(new(rect.x+1,rect.y+1,rect.width-2,rect.height-2),Texture2D.whiteTexture);
            GUI.color=Color.white;_label.normal.textColor=new(.9f,.94f,.96f,1);
            LastBounds=rect;
            if(introduction)
            {
                IntroNoticeVisual.Draw(rect,release?ReleaseNotice.RemainingFraction:settingsIntroduction?SettingsIntro.RemainingFraction:OrientationIntro.RemainingFraction);
                _closeLabel??=new GUIStyle(GUI.skin.label){fontSize=16,alignment=TextAnchor.MiddleCenter};
                _closeLabel.normal.textColor=new(.9f,.94f,.96f,1);
                var close=release?new Rect(rect.x+rect.width-40,rect.y,40,34):new Rect(rect.x+rect.width-28,rect.y+4,22,22);
                GUI.Label(close,"×",_closeLabel);
                if(release)ReleaseNotice.Painted(rect,close);else if(settingsIntroduction)SettingsIntro.Painted(close);else OrientationIntro.Painted(close);
            }
            else
            {
                GUI.Label(new(rect.x+12,rect.y+4,textWidth,rect.height-8),text,_label);
                if(_source==Source.Insert)SmartInsertFeedback.Painted(now);
            }
        }
        finally{GUI.enabled=enabled;GUI.matrix=matrix;GUI.depth=depth;GUI.color=color;GUI.contentColor=content;}
    }
    internal static void Reset(){_label=_closeLabel=null;IntroNoticeVisual.Reset();LastBounds=default;_surfaceFailed=false;_badInsert=_badArrange=_watermark=0;}
}
