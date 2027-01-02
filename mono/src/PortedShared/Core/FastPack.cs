using System.Threading;
using SmartInventoryArrange.Core;
/// One engine. Whole ItemId groups are placed as ready-made blocks at the first free cell of a bit board.
/// Every call is a cold solve: nothing is kept between calls. Work is limited by a fixed step budget, never by a clock.
public sealed class FastPack
{
    public sealed class Block
    {
        public ulong[] R=null!,Box=null!;public ulong[][] Masks=null!;
        public int Nooks=-1,Flow,Edge,W,H,Fx,Top,Group,Rows,Single,Bad,Tail,ItemH,Iw,Kind,K,N,S,No,HighRows,LowW;public bool Ex,Full,Bent,Turned,Extra,Held,Pooled,Ready;
        public int[] Dx=null!,Dy=null!,Pose=null!; // only for blocks that are not a plain grid
        public int[] Ry=null!,Rn=null!,Rl=null!,Rr=null!,Rb=null!;
        // Kind 0: rows of K. Kind 1: K rows, filled column by column. Kind 2: listed.
        public void Slot(int i,out int x,out int y,out int o)
        {
            if(Kind==2){if(Dx==null)Spread();x=Dx![i];y=Dy[i];o=Pose[i];return;}
            o=Pose0;
            if(Kind==0){x=i%K*Iw;y=i/K*ItemH;return;}
            int cols=(N+K-1)/K,last=N-(cols-1)*K;// the first "last" rows are full
            if(i<last*cols){x=i%cols*Iw;y=i/cols*ItemH;}else{i-=last*cols;x=i%(cols-1)*Iw;y=(last+i/(cols-1))*ItemH;}
        }
        public int Pose0;
        // a stream of single cells lists them only when asked, since most tries are thrown away
        void Spread(){var dx=new int[N];Dy=new int[N];Pose=new int[N];int k=0;for(int r=0;r<H;r++)for(ulong m=R[r];m!=0;m&=m-1){dx[k]=Tz(m);Dy[k]=r;Pose[k++]=Pose0;}Dx=dx;}
        public int RowN(int r){if(Kind!=2)return Kind==0?Math.Min(K,N-r*K):(N-r+K-1)/K;if(!Ready)Lines();return Rn[r];}
        public int RowY(int r){if(Kind!=2)return r*ItemH;if(!Ready)Lines();return Ry![r];}
        public int RowL(int r){if(Kind!=2)return 0;if(!Ready)Lines();return Rl[r];}
        public int RowR(int r){if(Kind!=2)return RowN(r)*Iw;if(!Ready)Lines();return Rr[r];}
        public int RowB(int r){if(Kind!=2)return (r+1)*ItemH;if(!Ready)Lines();return Rb[r];}
        // a poured shape keeps its items and lists its rows only when asked, since most tries are thrown away
        public int[] Wide=null!,Tall=null!;
        void Lines()
        {
            if(Ry==null||Ry.Length<Rows){int n=Rows+4;Ry=new int[n];Rn=new int[n];Rl=new int[n];Rr=new int[n];Rb=new int[n];}var ry=Ry;for(int r=0;r<Rows;r++)Rn[r]=Rr[r]=Rb[r]=0;int at=-1;
            for(int k=0;k<N;k++)
            {
                int x=Dx[k],y=Dy[k];if(at<0||ry[at]!=y){at++;ry[at]=y;Rl[at]=99;}
                Rn[at]++;Rl[at]=Math.Min(Rl[at],x);Rr[at]=Math.Max(Rr[at],x+Wide[Pose[k]]);Rb[at]=Math.Max(Rb[at],y+Tall[Pose[k]]);
            }
            Ready=true;
        }
    }
    sealed class Group
    {
        public int Id,N,Area,ItemH,Twin=-1,Best,Fewest;public bool Gun,EvenFits;public bool Anchor;public LayoutItem[] Items=null!;public Block[] Blocks=null!,All=null!,Locked=null!;
        public readonly Stack<Block> Spare=new(),Drops=new();public readonly Dictionary<int,Block> Ways=new();public Block[] Flows=null!;public (int dx,int shift,int pitch)[]? Weave;public Block[] Ones=null!;public Block Two=null!,Owt=null!;public ulong Tops;public int[] Start=null!,Wide=null!,Tall=null!;public long CatMask;public string Name="";public string Shape="";public ulong[][] Masks=null!;
    }
    public sealed class Stats{public long Nodes;public int Solutions,Height,Enclosed,Tries,Hmin;public string Why="";}
    readonly LayoutProblem p;readonly int W,PH;readonly ulong full;readonly bool open;readonly ulong[] blocked,occ,box,real,gbox,reach,patch;
    readonly List<Group> plain=new(),gunKinds=new();readonly Dictionary<string,int> cats=new(StringComparer.Ordinal);readonly Dictionary<string,Group> gunCache=new(StringComparer.Ordinal);
    Group[] groups=new Group[0];int[] px=new int[0],py=new int[0],ox=new int[0],oy=new int[0];Block?[] pb=new Block?[0];
    // per depth: candidate numbers and scores, free width per row, height of the kind above
    readonly int[][] candNo=new int[65][],candScore=new int[65][],widths=new int[65][],roofs=new int[65][];Block[] table=new Block[0];
    int HL,style,bound=99,tidy=80,found,want,invBound=int.MaxValue;readonly int[] col=new int[64];long nodes,limit;bool stop;ulong allGroups,salt;
    readonly ulong[] dead=new ulong[1<<13],sumKey=new ulong[1<<10],sumVal=new ulong[1<<10];
    public Stats Info=new();public int GunBound;
    static readonly int[] Bruijn=MakeBruijn();
    static int[] MakeBruijn(){var t=new int[64];for(int i=0;i<64;i++)t[(0x03f79d71b4cb0a89UL<<i)>>58]=i;return t;}
    public static int Tz(ulong v)=>v==0?64:Bruijn[((v&(ulong)-(long)v)*0x03f79d71b4cb0a89UL)>>58];
    static int Pop(ulong v){v-=(v>>1)&0x5555555555555555UL;v=(v&0x3333333333333333UL)+((v>>2)&0x3333333333333333UL);v=(v+(v>>4))&0x0f0f0f0f0f0f0f0fUL;return (int)((v*0x0101010101010101UL)>>56);}
    static ulong Reverse(ulong v)
    {
        v=(v>>1)&0x5555555555555555UL|(v&0x5555555555555555UL)<<1;v=(v>>2)&0x3333333333333333UL|(v&0x3333333333333333UL)<<2;v=(v>>4)&0x0f0f0f0f0f0f0f0fUL|(v&0x0f0f0f0f0f0f0f0fUL)<<4;
        v=(v>>8)&0x00ff00ff00ff00ffUL|(v&0x00ff00ff00ff00ffUL)<<8;v=(v>>16)&0x0000ffff0000ffffUL|(v&0x0000ffff0000ffffUL)<<16;return v>>32|v<<32;
    }
    static ulong Ones(int n)=>n>=64?~0UL:(1UL<<n)-1;
    // Rows and sets of kinds are 64-bit masks. Anything larger, or nothing to arrange, belongs to the caller's fallback.
    public static bool Supports(LayoutProblem p)
    {
        if(p.Items.Count==0||p.Width<1||p.Height<1||p.Width>62||p.Height>62)return false;
        var kinds=new Dictionary<string,LayoutItem>(StringComparer.Ordinal);HashSet<string>? more=null;
        foreach(var i in p.Items)if(!kinds.TryGetValue(i.ItemId,out var first))kinds.Add(i.ItemId,i);else if(!Alike(first,i))(more??=new(StringComparer.Ordinal)).Add(i.ItemId+"/"+Poses(i));
        return kinds.Count+(more?.Count??0)<=62;
    }
    public FastPack(LayoutProblem problem)
    {
        p=problem;W=p.Width;PH=p.Height;full=Ones(W);
        blocked=new ulong[PH+1];occ=new ulong[PH+1];box=new ulong[PH+1];real=new ulong[PH+1];gbox=new ulong[PH+1];reach=new ulong[PH+1];patch=new ulong[PH+1];
        for(int y=0;y<PH;y++)for(int x=0;x<W;x++)if(!p.Usable[x,y])blocked[y]|=1UL<<x;
        foreach(var f in p.Fixed)foreach(var c in f.Mask.Cells)blocked[f.Y+c.Y]|=1UL<<(f.X+c.X);
        falls=new int[W+1];for(int w=1;w<=W;w++)falls[w]=(int)(FallCost*Math.Pow((double)w/W,.7)+.5);
        open=PH<64;foreach(var v in blocked)open&=v==0;
        var items=new LayoutItem[p.Items.Count];for(int i=0;i<items.Length;i++)items[i]=p.Items[i];
        Array.Sort(items,(a,b)=>{int c=string.CompareOrdinal(a.ItemId,b.ItemId);return c!=0?c:string.CompareOrdinal(a.StableId,b.StableId);});
        for(int i=0;i<items.Length;)
        {
            int j=i+1;while(j<items.Length&&items[j].ItemId==items[i].ItemId)j++;
            var set=new LayoutItem[j-i];Array.Copy(items,i,set,0,j-i);i=j;
            foreach(var part in Outlines(set)){var g=Make(part);g.Name=part.Length==set.Length?set[0].ItemId:set[0].ItemId+"/"+Poses(part[0]);if(g.Gun)gunKinds.Add(g);else{plain.Add(g);Build(g);}}
        }
        GunBound=gunKinds.Count==0?0:GunUnlockBound.Analyze(p).Value;
    }
    static bool Alike(LayoutItem a,LayoutItem b)
    {
        var x=a.Orientations;var y=b.Orientations;if(ReferenceEquals(x,y))return true;if(x.Count!=y.Count)return false;
        for(int i=0;i<x.Count;i++)if(x[i].GameOrientation!=y[i].GameOrientation||x[i].Mask.Signature!=y[i].Mask.Signature)return false;return true;
    }
    static string Poses(LayoutItem i){string s="";foreach(var o in i.Orientations)s+=o.GameOrientation+":"+o.Mask.Signature+"/";return s;}
    // The player can mirror a held item, so one kind may come in several outlines. Each is arranged as a kind of its own.
    static List<LayoutItem[]> Outlines(LayoutItem[] set)
    {
        if(Array.TrueForAll(set,i=>Alike(set[0],i)))return new(){set};
        var by=new SortedDictionary<string,List<LayoutItem>>(StringComparer.Ordinal);foreach(var i in set){string k=Poses(i);if(!by.TryGetValue(k,out var l))by[k]=l=new();l.Add(i);}
        var r=new List<LayoutItem[]>();foreach(var l in by.Values)r.Add(l.ToArray());return r;
    }
    static ulong[] Bits(ShapeMask m){var r=new ulong[m.Height];foreach(var c in m.Cells)r[c.Y]|=1UL<<c.X;return r;}
    static bool Hit(ulong[] a,int ax,int ay,ulong[] b,int bx,int by)
    {
        for(int y=Math.Max(ay,by);y<Math.Min(ay+a.Length,by+b.Length);y++)if(((a[y-ay]<<ax)&(b[y-by]<<bx))!=0)return true;return false;
    }
    int Zero(LayoutItem i){for(int k=0;k<i.Orientations.Count;k++)if(i.Orientations[k].GameOrientation==0)return k;return 0;}
    static readonly string[] AnchorWords={"container","storage","backpack","bag","machine","device","appliance"};
    Group Make(LayoutItem[] items)
    {
        var os=items[0].Orientations;var m=os[Zero(items[0])].Mask;var g=new Group{N=items.Length,Items=items,ItemH=m.Height,Area=items.Length*m.Area,Gun=GunUnlockBound.IsGun(items[0])};
        g.Shape=m.Signature;if(g.Gun)foreach(var o in os)g.Shape+="/"+o.GameOrientation+":"+o.Mask.Signature;
        g.Masks=new ulong[os.Count][];for(int i=0;i<g.Masks.Length;i++)g.Masks[i]=Bits(os[i].Mask);
        foreach(var c in items[0].Categories){foreach(var word in AnchorWords)if(c.IndexOf(word,StringComparison.OrdinalIgnoreCase)>=0)g.Anchor=true;if(!cats.TryGetValue(c,out int k))cats[c]=k=cats.Count;if(k<63)g.CatMask|=1L<<k;}
        return g;
    }
    // ---- blocks ------------------------------------------------------------------------------------------------
    void Build(Group g)
    {
        var made=new List<Block>();var os=g.Items[0].Orientations;int zero=Zero(g.Items[0]);
        Grid(g,made,zero,os[zero].Mask);
        if(g.Gun)
        {
            for(int i=0;i<os.Count;i++)if(i!=zero&&(g.N==1||os[i].Mask.Width<=os[i].Mask.Height))Grid(g,made,i,os[i].Mask);
            Interlock(g,made);
            foreach(var b in made){b.Single=Singles(g,b);b.Turned=g.N==1&&b.Pose0!=zero&&os[b.Pose0].Mask.Width>os[b.Pose0].Mask.Height;b.Extra|=b.Turned;}
        }
        g.All=Index(made);int best=int.MaxValue;foreach(var b in made)best=Math.Min(best,b.Single);g.Best=made.Count==0?0:best;
        g.Locked=g.Gun?Index(made.FindAll(b=>b.Single==best)):g.All;
    }
    static Block[] Index(List<Block> l){var a=l.ToArray();Array.Sort(a,(x,y)=>x.Top!=y.Top?x.Top.CompareTo(y.Top):x.Rows!=y.Rows?x.Rows.CompareTo(y.Rows):x.Kind!=y.Kind?x.Kind.CompareTo(y.Kind):x.W.CompareTo(y.W));return a;}
    void Grid(Group g,List<Block> made,int o,ShapeMask m)
    {
        int w=m.Width,h=m.Height,n=g.N;bool rect=m.Area==w*h;var mask=g.Masks[o];
        if(!rect||g.Gun)
        {
            // any other outline: same grid, listed, kept only when each kind stays in one piece; also with the tightest pitch
            int tx=1;while(tx<w&&Hit(mask,0,0,mask,tx,0))tx++;int ty=1;while(ty<h&&(Hit(mask,0,0,mask,0,ty)||Hit(mask,0,0,mask,tx,ty)||Hit(mask,tx,0,mask,0,ty)))ty++;
            for(int pass=0;pass<2;pass++)
            {
                int sx=pass==0?w:tx,sy=pass==0?h:ty;if(pass==1&&sx==w&&sy==h)break;
                for(int k=Math.Min(n,(W-w)/sx+1);k>=1;k--)
                {
                    int rows=(n+k-1)/k;if((rows-1)*sy+h>PH)break;var s=new (int x,int y,int o)[n];for(int i=0;i<n;i++)s[i]=(i%k*sx,i/k*sy,o);Listed(g,made,s,rows);
                }
                for(int r=2;r<=n&&(r-1)*sy+h<=PH;r++)
                {
                    int cols=(n+r-1)/r;if(cols<2)break;if((cols-1)*sx+w>W||cols*r-n<=1)continue;
                    var s=new (int x,int y,int o)[n];int c=0;for(int y=0;y<r;y++)for(int x=0;x<cols;x++)if(x*r+y<n)s[c++]=(x*sx,y*sy,o);Listed(g,made,s,r);
                }
            }
            return;
        }
        int wide=W/w;
        for(int k=Math.Min(n,wide);k>=1;k--)
        {
            int rows=(n+k-1)/k;if(rows*h>PH)break;
            var R=new ulong[rows*h];ulong a=Ones(k*w),z=Ones((n-(rows-1)*k)*w);for(int y=0;y<R.Length;y++)R[y]=y<(rows-1)*h?a:z;
            made.Add(Describe(g,new Block{R=R,Box=R,W=k*w,H=R.Length,Top=k*w,Kind=0,K=k,Rows=rows,Full=n%k==0,HighRows=(rows-1)*h,LowW=(n-(rows-1)*k)*w},w,h,o));
        }
        for(int r=2;r<=n&&r*h<=PH;r++)
        {
            int cols=(n+r-1)/r;if(cols<2)break;if(cols>wide||cols*r-n<=1)continue;
            var R=new ulong[r*h];int last=n-(cols-1)*r;ulong a=Ones(cols*w),z=Ones((cols-1)*w);for(int y=0;y<R.Length;y++)R[y]=y<last*h?a:z;
            made.Add(Describe(g,new Block{R=R,Box=R,W=cols*w,H=R.Length,Top=cols*w,Kind=1,K=r,Rows=r,HighRows=last*h,LowW=(cols-1)*w},w,h,o));
        }
    }
    void Capacity(Group g,int w,int h)
    {
        int n=g.N;g.EvenFits=true;g.Fewest=(n+W/w-1)/(W/w);bool any=false;foreach(var v in blocked)any|=v!=0;
        if(!any){if(g.Fewest*h>PH)g.Fewest=n;return;}
        // cap[y,x]: how many whole items fit side by side from x in the band starting at y
        var cap=new int[PH,W+w];var mask=g.Masks[Zero(g.Items[0])];
        for(int y=0;y+h<=PH;y++)for(int x=W-w;x>=0;x--){bool hit=false;for(int r=0;r<h&&!hit;r++)hit=(blocked[y+r]&(mask[r]<<x))!=0;cap[y,x]=hit?0:1+cap[y,x+w];}
        int fewest=int.MaxValue;bool even=false;
        for(int y=0;y+h<=PH;y++)for(int x=0;x+w<=W;x++)
        {
            int sum=0,r=0;for(;y+(r+1)*h<=PH&&r<fewest&&sum<n;r++){int c=cap[y+r*h,x];if(c==0)break;sum+=c;}
            if(sum<n)continue;if(r<fewest){fewest=r;even=false;}
            if(!even){bool ok=true;for(int i=0;i<r&&ok;i++)ok=cap[y+i*h,x]>=n/r+(i<n%r?1:0);even=ok;}
        }
        g.Fewest=fewest==int.MaxValue?n:fewest;g.EvenFits=even;
    }
    // Row facts used by the tidiness rules: fewest rows, evenly filled, no one-wide side tail.
    Block Describe(Group g,Block b,int w,int h,int o)
    {
        b.Masks=g.Masks;b.N=g.N;b.ItemH=h;b.Iw=w;b.Pose0=o;if(g.N<2||g.Gun)return b;
        if(g.Fewest==0)Capacity(g,w,h);int n=b.Rows,max=0,min=int.MaxValue,run=0,best=0,fewest=g.Fewest,low=g.N/n,extra=g.N%n;bool even=true;
        for(int r=0;r<n;r++){int c=b.RowN(r);max=Math.Max(max,c);min=Math.Min(min,c);run=c==1?run+1:0;best=Math.Max(best,run);if(c!=low+(r<extra?1:0))even=false;}
        if(n>fewest){b.Ex=min>=2&&max-min<=1;b.Bad=b.Ex?0:1;}else if(!even&&g.EvenFits)b.Bad=1;
        if(best>=2&&max>=2||fewest==1&&n>=3&&max==1)b.Tail=1;return b;
    }
    void Listed(Group g,List<Block> made,(int x,int y,int o)[] s,int rows,bool late=false)
    {
        if(!Joined(g,s))return;int n=g.N,w=0,h=0,minx=int.MaxValue;foreach(var t in s)minx=Math.Min(minx,t.x);
        foreach(var t in s){var m=g.Masks[t.o];h=Math.Max(h,t.y+m.Length);foreach(var r in m)w=Math.Max(w,t.x-minx+64-Lead(r));}
        if(w>W||h>PH)return;var b=new Block{R=new ulong[h],Box=g.Gun?new ulong[h]:NoBox,W=w,H=h,Kind=2,Dx=new int[n],Dy=new int[n],Pose=new int[n],Rows=rows,Full=n%rows==0};
        for(int i=0;i<n;i++)
        {
            var m=g.Masks[s[i].o];int x=s[i].x-minx,pw=0;foreach(var r in m)pw=Math.Max(pw,64-Lead(r));b.Dx[i]=x;b.Dy[i]=s[i].y;b.Pose[i]=s[i].o;
            for(int y=0;y<m.Length;y++){b.R[s[i].y+y]|=m[y]<<x;if(g.Gun)b.Box[s[i].y+y]|=Ones(pw)<<x;}
        }
        if(g.Gun)for(int y=0;y<h;y++)b.Box[y]&=~b.R[y];
        foreach(var q in made)if(q.H==h&&q.W==w){bool same=true;for(int y=0;y<h&&same;y++)same=q.R[y]==b.R[y];if(same)return;}
        b.Fx=Tz(b.R[0]);b.Top=Tz(~(b.R[0]>>b.Fx));
        if(late){Sizes(g);b.Wide=g.Wide;b.Tall=g.Tall;}
        else{b.Ready=true;b.Ry=new int[rows];b.Rn=new int[rows];b.Rl=new int[rows];b.Rr=new int[rows];b.Rb=new int[rows];int at=-1;
        for(int i=0;i<n;i++)
        {
            int r=0;while(r<=at&&b.Ry[r]!=b.Dy[i])r++;var m=g.Items[0].Orientations[b.Pose[i]].Mask;
            if(r>at){at=r;b.Ry[r]=b.Dy[i];b.Rl[r]=99;}
            b.Rn[r]++;b.Rl[r]=Math.Min(b.Rl[r],b.Dx[i]);b.Rr[r]=Math.Max(b.Rr[r],b.Dx[i]+m.Width);b.Rb[r]=Math.Max(b.Rb[r],b.Dy[i]+m.Height);
        }}
        var f=g.Items[0].Orientations[b.Pose[0]].Mask;made.Add(Describe(g,b,f.Width,f.Height,b.Pose[0]));
    }
    // Shapes left out on the second go at a first layout: in a nearly full box they thin out that search.
    void Later(Group g,List<Block> made,(int x,int y,int o)[] s,int rows){int n=made.Count;Listed(g,made,s,rows);for(;n<made.Count;n++)made[n].Extra=true;}
    // Rows of upright guns whose outlines hook into each other.
    void Interlock(Group g,List<Block> made)
    {
        var os=g.Items[0].Orientations;
        for(int a=0;a<os.Count;a++)for(int b=0;b<os.Count;b++)
        {
            var ma=os[a].Mask;var mb=os[b].Mask;if(a==b||ma.Height!=mb.Height||ma.Width>ma.Height||mb.Width>mb.Height)continue;
            int most=Math.Min(g.N,W);var X=new int[most];int fit=0;
            for(int i=0;i<most;i++)
            {
                var m=g.Masks[(i&1)==0?a:b];int x=i==0?0:X[i-1]+1;
                for(;x<W;x++){bool hit=false;for(int j=Math.Max(0,i-3);j<i&&!hit;j++)hit=Hit(g.Masks[(j&1)==0?a:b],X[j],0,m,x,0);if(!hit)break;}
                if(x+((i&1)==0?ma:mb).Width>W)break;X[i]=x;fit=i+1;
            }
            for(int k=fit;k>=2;k--)
            {
                int rows=(g.N+k-1)/k,pitch=1;var line=new ulong[ma.Height];for(int i=0;i<k;i++){var m=g.Masks[(i&1)==0?a:b];for(int r=0;r<m.Length;r++)line[r]|=m[r]<<X[i];}
                while(pitch<ma.Height&&Hit(line,0,0,line,0,pitch))pitch++;
                if((rows-1)*pitch+ma.Height>PH)break;
                int before=made.Count;
                for(int snake=1;snake>=0&&made.Count==before;snake--)
                {
                    var s=new (int x,int y,int o)[g.N];
                    for(int i=0;i<g.N;i++){int r=i/k,c=i%k,inRow=Math.Min(k,g.N-r*k);if(snake==1&&(r&1)==1)c=inRow-1-c;s[i]=(X[c],r*pitch,(c&1)==0?a:b);}
                    Listed(g,made,s,rows);
                    // a shorter last row may stand a little to the right, clear of what hangs down beside it
                    int last=(g.N-1)/k*k,room=0;if(last>0){for(int i=last;i<g.N;i++)room=Math.Max(room,s[i].x+os[s[i].o].Mask.Width);room=X[k-1]+(((k-1)&1)==0?ma:mb).Width-room;}
                    for(int d=1;d<=room;d=d<2||d==room?d+1:room)
                    {
                        var t=((int x,int y,int o)[])s.Clone();bool hit=false;for(int i=last;i<g.N;i++)t[i].x+=d;
                        for(int i=last;i<g.N&&!hit;i++)for(int j=0;j<last&&!hit;j++)hit=Hit(g.Masks[t[i].o],t[i].x,t[i].y,g.Masks[t[j].o],t[j].x,t[j].y);
                        if(!hit)Later(g,made,t,rows);
                    }
                }
                // an odd gun left over may also keep the normal direction: under the rows, left or right, or beside the last one
                int flat=Zero(g.Items[0]);var mf=os[flat].Mask;if((g.N&1)==0||mf.Width<=mf.Height)continue;
                int pairs=g.N-1,full=(pairs+k-1)/k,wide=0;var set=new (int x,int y,int o)[g.N];
                for(int i=0;i<pairs;i++){int r=i/k,c=i%k,inRow=Math.Min(k,pairs-r*k);if((r&1)==1)c=inRow-1-c;set[i]=(X[c],r*pitch,(c&1)==0?a:b);wide=Math.Max(wide,X[c]+((c&1)==0?ma:mb).Width);}
                for(int how=0;how<3;how++)
                {
                    int x=how==1?wide-mf.Width:0,y=(full-1)*pitch;if(x<0)continue;
                    for(;y+mf.Height<=PH;)
                    {
                        bool hit=false;for(int i=0;i<pairs&&!hit;i++)hit=Hit(g.Masks[set[i].o],set[i].x,set[i].y,g.Masks[flat],x,y);
                        if(!hit)break;if(how<2)y++;else if(++x+mf.Width>W)break;
                    }
                    if(y+mf.Height>PH||x+mf.Width>W)continue;set[pairs]=(x,y,flat);Later(g,made,set,full+(y==(full-1)*pitch?0:1));
                }
            }
        }
    }
    static int Singles(Group g,Block b)
    {
        var os=g.Items[0].Orientations;int single=0;
        for(int i=0;i<g.N;i++)
        {
            b.Slot(i,out int x,out int y,out int o);var m=os[o].Mask;bool pair=false;
            if(m.Width<=m.Height)for(int step=-1;step<=1&&!pair;step+=2)for(int j=i+step;j>=0&&j<g.N&&!pair;j+=step)
            {
                b.Slot(j,out int u,out int v,out int q);if(v!=y)break;var t=os[q].Mask;pair=t.Width<=t.Height&&m.Height==t.Height&&Math.Min(x+m.Width,u+t.Width)>Math.Max(x,u);
            }
            if(!pair)single++;
        }
        return single;
    }
    ulong[] joinA=new ulong[0],joinB=new ulong[0];
    bool Joined(Group g,(int x,int y,int o)[] s)
    {
        int h=0,left=int.MaxValue;foreach(var t in s){h=Math.Max(h,t.y+g.Masks[t.o].Length);left=Math.Min(left,t.x);}if(joinA.Length<h){joinA=new ulong[PH0+8];joinB=new ulong[PH0+8];}var own=joinA;var got=joinB;
        for(int i=0;i<g.N;)
        {
            int j=i;Array.Clear(own,0,h);Array.Clear(got,0,h);
            for(;j<g.N&&g.Items[j].ItemId==g.Items[i].ItemId;j++){var m=g.Masks[s[j].o];for(int r=0;r<m.Length;r++)own[s[j].y+r]|=m[r]<<(s[j].x-left);}
            got[s[i].y]=own[s[i].y]&(ulong)-(long)own[s[i].y];
            for(bool grow=true;grow;)
            {
                grow=false;
                for(int pass=0;pass<2;pass++)for(int k=0;k<h;k++)
                {
                    int y=pass==0?k:h-1-k;ulong v=(got[y]|(y>0?got[y-1]:0)|(y+1<h?got[y+1]:0))&own[y];for(ulong w;(w=(v|v<<1|v>>1)&own[y])!=v;)v=w;
                    if(v!=got[y]){got[y]=v;grow=true;}
                }
            }
            for(int y=0;y<h;y++)if(got[y]!=own[y])return false;i=j;
        }
        return true;
    }
    // ---- which guns share a block --------------------------------------------------------------------------------
    // 0: all guns of one outline together. 1: odd kinds in pairs. 2: like 1, the odd one alone. 3: every kind alone.
    List<Group[]> Plan(int variant)
    {
        var made=new List<Group[]>();var shapes=new List<string>();foreach(var g in gunKinds)if(!shapes.Contains(g.Shape))shapes.Add(g.Shape);
        foreach(var shape in shapes)
        {
            var kinds=gunKinds.FindAll(g=>g.Shape==shape);
            if(variant==3||kinds.Count==1){foreach(var k in kinds)made.Add(new[]{k});continue;}
            if(variant==0){made.Add(kinds.ToArray());continue;}
            var odd=new List<Group>();foreach(var k in kinds)if((k.N&1)==0)made.Add(new[]{k});else odd.Add(k);
            odd.Sort((a,b)=>a.N!=b.N?b.N.CompareTo(a.N):string.CompareOrdinal(a.Items[0].ItemId,b.Items[0].ItemId));if(variant==2)odd.Reverse();
            if((odd.Count&1)!=0){made.Add(new[]{odd[odd.Count-1]});odd.RemoveAt(odd.Count-1);}
            for(int i=0;i<odd.Count;i+=2)made.Add(new[]{odd[i],odd[i+1]});
        }
        return made;
    }
    Group Gun(Group[] kinds)
    {
        string key="";foreach(var k in kinds)key+=k.Name+"+";if(gunCache.TryGetValue(key,out var g))return g;
        var items=new List<LayoutItem>();foreach(var k in kinds)items.AddRange(k.Items);g=Make(items.ToArray());Build(g);gunCache[key]=g;return g;
    }
    bool lean;
    Block[] Blocks(Group g,bool locked){var a=locked?g.Locked:g.All;return lean&&g.Gun?Array.FindAll(a,b=>!b.Extra):a;}
    void Use(Group[] guns,bool locked)
    {
        lent.Clear();held.Clear();int n=plain.Count+guns.Length;groups=new Group[n];plain.CopyTo(groups);Array.Copy(guns,0,groups,plain.Count,guns.Length);Sort();
        if(px.Length<n){px=new int[n];py=new int[n];ox=new int[n];oy=new int[n];pb=new Block?[n];}
        int total=0;foreach(var g in plain)total+=Blocks(g,locked).Length;foreach(var g in guns)total+=Blocks(g,locked).Length;table=new Block[total];total=0;
        for(int i=0;i<n;i++)
        {
            var g=groups[i];g.Id=i;g.Tops=0;g.Twin=-1;g.Blocks=Blocks(g,locked);g.Start=new int[W+2];int at=0;
            for(int t=0;t<=W+1;t++){while(at<g.Blocks.Length&&g.Blocks[at].Top<t)at++;g.Start[t]=at;}
            foreach(var b in g.Blocks){b.Group=i;g.Tops|=1UL<<b.Top;b.No=total;table[total++]=b;}
            if(!g.Gun)for(int j=i-1;j>=0;j--)if(!groups[j].Gun&&g.N==groups[j].N&&g.Shape==groups[j].Shape){g.Twin=j;break;}
        }
        Array.Clear(sumKey,0,sumKey.Length);allGroups=Ones(n);
    }
    // ---- search ------------------------------------------------------------------------------------------------
    ulong Sums(ulong rem)
    {
        int at=(int)((rem*0x9E3779B97F4A7C15UL)>>54);if(sumKey[at]==rem)return sumVal[at];
        ulong s=1;for(ulong r=rem;r!=0&&(s&full)!=full;r&=r-1){ulong add=0;for(ulong q=groups[Tz(r)].Tops;q!=0;q&=q-1){int k=Tz(q);if(k<64)add|=s<<k;}s|=add;}
        sumKey[at]=rem;sumVal[at]=s;return s;
    }
    void Dfs(int y,ulong rem,int slack,int e,int depth,int bad,int inv,int deep)
    {
        if(bad>=bound||inv>=invBound&&bad+1>=bound)return;
        if(++nodes>limit){stop=true;return;}
        while(y<HL&&occ[y]==full)y++;
        if(rem==0){Leaf(bad);return;}
        if(y>=HL)return;
        ulong h=rem*0x9E3779B97F4A7C15UL+(ulong)e+(ulong)(bound-bad)*0x51ED27UL+(invBound==int.MaxValue?0:(ulong)(invBound-inv)*0x9E3779B1UL)+salt;for(int i=y;i<deep;i++){h=(h^occ[i])*0xD6E8FEB86659FD93UL;h^=h>>32;}
        if(h==0)h=1;int slot=(int)(h>>51);if(dead[slot]==h)return;
        int before=found;ulong free=~occ[y]&full;int x=Tz(free),gap=Tz(~(free>>x));
        int open=HL-y<=slack?slack/(HL-y):0,pass=Math.Min(slack,open+e+(box[y]==0?0:Pop((box[y]>>x)&Ones(gap))));
        ulong can;if(pass>=gap)can=~0UL;else{can=Sums(rem);for(int w=pass,st=1;w>0;st*=2){int by=Math.Min(st,w);can|=can<<by;w-=by;}}
        if((can>>gap&1)!=0)
        {
            int[] no=candNo[depth]??=new int[256],sc=candScore[depth]??=new int[256],free1=widths[depth]??=new int[65],roof=roofs[depth]??=new int[65];
            int count=0,left=0,tall=HL-y;
            if(y>0){int low=0;for(int k=0;k<gap;k++){int c=col[x+k];if(c>low)low=c;roof[k+1]=low==0?99:255-(low&255);}}
            if(x>0)while(left<tall&&(occ[y+left]>>(x-1)&1)!=0)left++;
            // free width from x that holds for this many rows
            free1[0]=gap;{int w=gap,k=0,near=deep-y;ulong mask=Ones(gap);for(;k<near;k++){ulong o=(occ[y+k]>>x)&mask;if(o!=0){w=Tz(o);mask=(1UL<<w)-1;}free1[k+1]=w;}for(;k<tall;k++)free1[k+1]=w;}
            // top widths whose rest of the row can still be filled: the fit table read backwards
            ulong wide=gap>=64?~0UL:Reverse(can<<(63-gap));
            for(ulong r=rem;r!=0;r&=r-1)
            {
                var g=groups[Tz(r)];ulong q=g.Tops&wide;if(q==0||g.Twin>=0&&(rem>>g.Twin&1)!=0)continue;
                for(;q!=0;q&=q-1)
                {
                    int top=Tz(q);
                    var bs=g.Blocks;int end=g.Start[top+1];
                    for(int k=g.Start[top];k<end;k++)
                    {
                        var b=bs[k];if(b.H>tall)continue;bool rises;
                        if(b.Kind!=2){if(free1[b.HighRows]<top||free1[b.H]<b.LowW)continue;rises=y>0&&b.ItemH>roof[top];}
                        else
                        {
                            int bx=x-b.Fx;if(bx<0||bx+b.W>W)continue;var R=b.R;bool hit=false;for(int i=0;i<R.Length;i++)if((occ[y+i]&(R[i]<<bx))!=0){hit=true;break;}
                            if(hit)continue;rises=y>0&&Rises(b,bx,y);
                        }
                        int s=b.S;if(top==gap)s+=60;
                        if(left>0){if(b.H==left)s+=TouchBonus;else if(b.H>left)s-=(style&4)!=0?0:50;}
                        if(b.Ex&&!(left>=b.H&&left>b.ItemH))s-=loose&&b.Full?left==b.H||x==0?0:tidy/6:tidy/3;
                        if(rises)s-=rise;
                        if(count==no.Length){Array.Resize(ref no,count*2);Array.Resize(ref sc,count*2);candNo[depth]=no;candScore[depth]=sc;}
                        no[count]=b.No;sc[count++]=s;
                    }
                }
            }
            while(!stop)
            {
                // best first, chosen one at a time: most positions never look past the first few
                int m=-1,top=int.MinValue;for(int i=0;i<count;i++)if(sc[i]>top){top=sc[i];m=i;}
                if(m<0)break;var b=table[no[m]];sc[m]=int.MinValue;
                int bx=x-b.Fx;var R=b.R;for(int k=0;k<R.Length;k++)occ[y+k]|=R[k]<<bx;
                if(b.Kind==2)for(int k=0;k<R.Length;k++)box[y+k]|=b.Box[k]<<bx;
                px[b.Group]=bx;py[b.Group]=y;pb[b.Group]=b;int up=y>0&&Rises(b,bx,y)?1:0;
                // per column: where the last block ends and how tall its items are (lower item wins a tie)
                var keep=saved[depth]??=new int[64];int mark=(y+b.H)<<8|(255-b.ItemH);for(int k=0;k<b.W;k++){keep[k]=col[bx+k];col[bx+k]=mark;}
                Dfs(y,rem&~(1UL<<b.Group),slack,e,depth+1,bad+b.Bad+b.Tail,inv+up,Math.Max(deep,y+b.H));
                for(int k=0;k<b.W;k++)col[bx+k]=keep[k];
                for(int k=0;k<R.Length;k++)occ[y+k]&=~(R[k]<<bx);
                if(b.Kind==2)for(int k=0;k<R.Length;k++)box[y+k]&=~(b.Box[k]<<bx);
            }
            if(!stop&&slack>0)
            {
                ulong bit=1UL<<x;
                if((box[y]&bit)!=0){occ[y]|=bit;Dfs(y,rem,slack-1,e,depth,bad,inv,Math.Max(deep,y+1));occ[y]&=~bit;}
                else
                {
                    bool clear=HL-y<=slack&&!(HL<PH&&(blocked[HL]&bit)!=0);for(int i=y;i<HL&&clear;i++)if((occ[i]&bit)!=0)clear=false;
                    if(clear){for(int i=y;i<HL;i++)occ[i]|=bit;Dfs(y,rem,slack-(HL-y),e,depth,bad,inv,HL);for(int i=y;i<HL;i++)occ[i]&=~bit;}
                    if(!stop&&e>0){occ[y]|=bit;Dfs(y,rem,slack-1,e-1,depth,bad,inv,Math.Max(deep,y+1));occ[y]&=~bit;}
                }
            }
        }
        if(!stop&&found==before)dead[slot]=h;
    }
    const int RiseCost=45,TallWeight=120,TouchBonus=90;int rise=RiseCost;bool loose;int[][] saved=new int[65][];
    bool Rises(Block b,int bx,int y)
    {
int low=0,limit=(y<<8)|255;for(int k=bx;k<bx+b.W;k++)if(col[k]>low&&col[k]<=limit)low=col[k];return low!=0&&b.ItemH>255-(low&255);
    }
    // ---- second construction: groups in order, each into the corner that touches most -------------------------------
    ulong[][] runs=new ulong[0][];int[] runStamp=new int[0];int[] order=new int[0];ulong[] fitNow=new ulong[1],fitUp=new ulong[1];
    ulong Fits(Block b,int y)
    {
        var o=occ;ulong a=o[y];
        if(b.Kind!=2)
        {
            // two boxes under each other: join their rows first, then look for one wide enough run in each
            int r=0,m=b.HighRows,h=b.H;ulong z=~0UL;
            if(m>0){z=~a&full;if(z==0||(z=Runs(z,b.W))==0)return 0;if(m>1){for(r=1;r<m;r++)a|=o[y+r];if((z=Runs(~a&full,b.W))==0)return 0;}r=m;if(m==h)return z;}
            a=0;for(;r<h;r++)a|=o[y+r];return z&Runs(~a&full,b.LowW);
        }
        ulong f=~0UL;var rows=b.R;
        for(int r=0;r<rows.Length;r++)
        {
            ulong free=~o[y+r]&full,m=rows[r];if(m==0)continue;int at=Tz(m);ulong t=m>>at;if((t&(t+1))==0)f&=Runs(free,64-Lead(t))>>at;
            else for(;m!=0;m&=m-1)f&=free>>Tz(m);
            if(f==0)return 0;
        }
        return f;
    }
    static ulong Runs(ulong f,int w){int have=1;while(have<w){int by=Math.Min(have,w-have);f&=f>>by;have+=by;}return f;}
    static int Lead(ulong v){if(v==0)return 64;int n=0;if((v>>32)==0){n+=32;v<<=32;}if((v>>48)==0){n+=16;v<<=16;}if((v>>56)==0){n+=8;v<<=8;}if((v>>60)==0){n+=4;v<<=4;}if((v>>62)==0){n+=2;v<<=2;}return (v>>63)==0?n+1:n;}
    int Touching(Block b,int x,int y)
    {
        int c=0,h=b.H;var o=occ;var rows=b.R;ulong up=y==0?~0UL:o[y-1],before=0,wall=~full,m=rows[0]<<x,here=o[y]|wall;
        if(b.Edge==0){int all=0;ulong w=0;for(int r=0;r<h;r++){ulong v=rows[r],n=r+1<h?rows[r+1]:0;all+=Pop(v&~(v<<1))+Pop(v&~(v>>1))+Pop(v&~w)+Pop(v&~n);w=v;}b.Edge=all;}
        for(int r=0;r<h;r++)
        {
            ulong next=r+1<h?rows[r+1]<<x:0,under=y+r+1<HL?o[y+r+1]:~0UL;
            c+=Pop(m&~(m<<1)&((here<<1)|1))+Pop(m&~(m>>1)&(here>>1|(W==64?1UL<<63:0)))+Pop(m&~before&up)+Pop(m&~next&under);before=m;m=next;up=o[y+r];here=under|wall;
        }
        return c*200/b.Edge;
    }
    bool Loose(Group g,int start)
    {
        // same kind may bend around corners: one item after the other at the first free place that touches the group
        var o=Zero(g.Items[0]);var m=g.Masks[o];int w=g.Items[0].Orientations[o].Mask.Width,h=m.Length;if(h>HL)return false;
        var s=new (int x,int y,int o)[g.N];var saved=(ulong[])occ.Clone();var near=new ulong[PH+2];int n=0,skip=start;
        for(;n<g.N;n++)
        {
            bool put=false;
            for(int y=0;y+h<=HL&&!put;y++)for(int x=0;x+w<=W&&!put;x++)
            {
                bool hit=false;for(int r=0;r<h&&!hit;r++)hit=(occ[y+r]&(m[r]<<x))!=0;if(hit)continue;
                if(n==0){if(skip-->0)continue;}else{bool beside=false;for(int r=0;r<h&&!beside;r++)beside=(near[y+r+1]&(m[r]<<x))!=0;if(!beside)continue;}
                s[n]=(x,y,o);for(int r=0;r<h;r++){ulong v=m[r]<<x;occ[y+r]|=v;near[y+r]|=v;near[y+r+1]|=v<<1|v>>1;near[y+r+2]|=v;}put=true;
            }
            if(!put)break;
        }
        Array.Copy(saved,occ,occ.Length);nodes+=n*(1+HL/4);if(n<g.N)return false;
        int minx=99,miny=99;foreach(var a in s){minx=Math.Min(minx,a.x);miny=Math.Min(miny,a.y);}
        var ys=new List<int>();for(int i=0;i<n;i++){s[i]=(s[i].x,s[i].y-miny,o);if(!ys.Contains(s[i].y))ys.Add(s[i].y);}
        Array.Sort(s,(a,b)=>a.y!=b.y?a.y.CompareTo(b.y):a.x.CompareTo(b.x));var made=new List<Block>();Listed(g,made,s,ys.Count);if(made.Count==0)return false;
        var z=made[0];z.Group=g.Id;z.Bad++;z.Ex=false;z.Bent=true;Put(g.Id,z,minx,miny);return true;
    }
    void Put(int i,Block b,int x,int y){var o=occ;var r=b.R;for(int k=0;k<r.Length;k++)o[y+k]|=r[k]<<x;px[i]=x;py[i]=y;pb[i]=b;}
    bool Corner(int t,long steps,bool bend)
    {
        token.ThrowIfCancellationRequested();int n=groups.Length;if(order.Length<n)order=new int[n];for(int y=0;y<PH;y++)occ[y]=blocked[y];
        var rank=new int[n];for(int i=0;i<n;i++)
        {
            var g=groups[i];order[i]=i;int v=(t%3)==0?g.Area*8:(t%3)==1?g.ItemH*60+g.Area*2:(g.ItemH*g.Items[0].Orientations[0].Mask.Width)*40+g.Area;if(g.Gun)v+=v/2;
            if(t>=3)v=(int)(v*(700+(long)(((ulong)(i+1)*0x9E3779B97F4A7C15UL^(ulong)(t+7)*0xC2B2AE3D27D4EB4FUL)*0xD6E8FEB86659FD93UL>>54)*600/1024)/1000);rank[i]=v;
        }
        for(int i=1;i<n;i++){int v=order[i],j=i-1;while(j>=0&&rank[order[j]]<rank[v]){order[j+1]=order[j];j--;}order[j+1]=v;}
        stop=false;nodes=0;limit=steps;found=0;want=1;Info.Tries++;int bad=0,down=(t&4)==0?6:2;bool done=true;
        for(int q=0;q<n&&done;q++)
        {
            var g=groups[order[q]];int best=int.MinValue,bx=0,by=0;Block? bb=null;
            foreach(var b in g.Blocks)
            {
                if(b.H>HL)continue;ulong above=0;int fine=(b.Bad+b.Tail)*tidy/2;nodes+=1+HL/8;
                for(int y=0;y+b.H<=HL;y++)
                {
                    ulong f=Fits(b,y),c=f&~(f<<1)&~above;above=f;
                    for(;c!=0;c&=c-1){int x=Tz(c),v=Touching(b,x,y)-y*down-fine;if(v>best){best=v;bb=b;bx=x;by=y;}}
                }
            }
            if(bb!=null){Put(g.Id,bb,bx,by);bad+=bb.Bad+bb.Tail;continue;}
            done=false;if(bend&&!g.Gun)for(int k=0;k<4&&!done;k++)done=Loose(g,k*3);if(done)bad+=pb[g.Id]!.Bad+pb[g.Id]!.Tail;
        }
        if(done){bound=99;Leaf(bad);}Info.Nodes+=nodes;return done;
    }
    // ---- judging a finished layout -------------------------------------------------------------------------------
    // Same meaning as the author's diagnostics: layer 2 (rows) and layer 3 (tail joins).
    void Tidy(int bad)
    {
        int l2=bad,l3=0,n=groups.Length;
        for(int i=0;i<n;i++)
        {
            var b=pb[i]!;int bx=px[i],by=py[i],last=b.Rows-1;
            if(b.Ex)
            {
                int bottom=by+b.RowB(last),right=bx+b.W;bool ok=false;
                for(int j=0;j<n&&!ok;j++)if(j!=i&&py[j]<=by&&py[j]+pb[j]!.H>=bottom&&pb[j]!.ItemH>b.ItemH)
                {
                    var o=pb[j]!;for(int r=0;r<o.Rows;r++)
                    {
                        int y=py[j]+o.RowY(r),e=py[j]+o.RowB(r);if(y>by||e<bottom||e-y<=b.ItemH)continue;
                        if(px[j]+o.RowR(r)==bx||px[j]+o.RowL(r)==right){ok=true;break;}
                    }
                }
                if(!ok&&eye&&b.Full)for(int j=0;j<n&&!ok;j++)ok=j!=i&&py[j]==by&&py[j]+pb[j]!.H==by+b.H&&(px[j]+pb[j]!.W==bx||px[j]==bx+b.W);
                if(!ok)l2++;
            }
            if(last>0&&b.RowL(last)==0)
            {
                int most=0;for(int r=0;r<last;r++)most=Math.Max(most,b.RowN(r));if(b.RowN(last)>=most)continue;
                int y=by+b.RowY(last),right=bx+b.RowR(last),edge=bx+b.W,bottom=by+b.RowB(last);
                for(int j=0;j<n;j++)if(j!=i&&py[j]==y&&px[j]>=right&&px[j]<edge)
                {
                    var o=pb[j]!;if(y+o.RowB(0)!=bottom||y+o.H>bottom)l3++;
                }
            }
        }
        key[4]=l2;key[5]=l3;
    }
    // Lower is better, compared left to right: guns, height, holes, then the author's layers 2-5, then blank shape and categories.
    const int Keys=13;readonly int[] key=new int[Keys],levelKey=new int[Keys],bestKey=new int[Keys];bool levelAny,bestAny;
    int[] sx=new int[0],sy=new int[0],bx0=new int[0],by0=new int[0];Block[] sb=new Block[0],bb0=new Block[0];Group[] bestGroups=new Group[0];
    // Once a low layout is known, the look of the whole outline decides (key 12), after unpaired guns only.
    bool eye;int lowest;
    int Cmp(int[] a,int[] b,int n=Keys)
    {
        if(eye){int c=a[0].CompareTo(b[0]);if(c!=0)return c;c=a[12].CompareTo(b[12]);if(c!=0)return c;c=a[11].CompareTo(b[11]);if(c!=0)return c;}
        for(int i=0;i<n;i++){int c=a[i].CompareTo(b[i]);if(c!=0)return c;}return 0;
    }
    void Leaf(int bad)
    {
        found++;Info.Solutions++;Tidy(bad);nodes+=4;
        int c=0;if(levelAny&&!eye){c=key[4].CompareTo(levelKey[4]);if(c==0)c=key[5].CompareTo(levelKey[5]);}
        if(!levelAny||c<=0||levelKey[3]>0)
        {
            nodes+=8;int n=groups.Length;Fill();bool moved=Settle();if(open&&Arrange()){moved=true;Settle(false);}if(moved)Tidy(bad);Shape();key[10]=0;
            if(eye)
            {
                Look();c=levelAny?key[12]-levelKey[12]:-1;
                if(c<0||key[0]!=levelKey[0]){nodes+=8;Space();key[10]=-Near();c=levelAny?Cmp(key,levelKey):-1;}
            }
            else
            {
                // cheap numbers first: when the level has no holes, an untidier layout can stop here
                c=!levelAny||levelKey[3]>0?-1:key[4]!=levelKey[4]?key[4]-levelKey[4]:key[5]!=levelKey[5]?key[5]-levelKey[5]:key[6]-levelKey[6];
                if(c<=0){nodes+=8;Space();c=levelAny?Cmp(key,levelKey,10):-1;if(c<=0){key[10]=-Near();if(c==0)c=key[10]-levelKey[10];}}
            }
            if(c<0)
            {
                if(!eye)Look();
                Array.Copy(key,levelKey,Keys);levelAny=true;if(sx.Length<n){sx=new int[n];sy=new int[n];sb=new Block[n];}
                Array.Copy(px,sx,n);Array.Copy(py,sy,n);Array.Copy(pb,sb,n);if(!eye){bound=Math.Max(1,levelKey[4]+1);if(levelKey[5]==0)invBound=levelKey[6]+1;}
            }
            Array.Copy(ox,px,n);Array.Copy(oy,py,n);
        }
        if(found>=want||Perfect(levelKey))stop=true;
    }
    // The outline as the eye sees it. Best is a staircase: full rows on top, blank only at the right end and below.
    // dent: blank with something to its right or below it. strip: blank at the right above the last line. rag: steps along the bottom.
    void Look(){Outline();Finish();}
    int outline;
    // a row that is open under the last items costs by the share of the width: one block that hangs down over the rest is
    // worse than a last row that is not quite full
    readonly int[] falls;
    int Outline(int most=int.MaxValue)
    {
        int n=groups.Length,h=0,low=PH,far=most>int.MaxValue-100?int.MaxValue:most+60;for(int i=0;i<n;i++)h=Math.Max(h,bottom[i]);
        for(int i=0;i<n;i++)if(bottom[i]==h)low=Math.Min(low,h-pb[i]!.ItemH);
        ulong below=0,air=full,shut=0,hang=full;int sum=RowCost*W*h,rag=0,last=-1;beside=0;var real=this.real;var blocked=this.blocked;
        for(int y=h-1;y>=0;y--)
        {
            ulong m=real[y],free=~(m|blocked[y])&full,d=free&(Ones(64-Lead(m))|below);below|=m;if(d!=0)sum+=DentCost*Pop(d);hang&=free;if(hang!=0)sum+=falls[Pop(hang)];if(y<low&&free!=d){int c=Pop(free&~d);beside+=c;sum+=StripCost*c;}
            // blanks that the open space under the last row does not reach, counted once each
            if(free==0){air=0;shut=0;continue;}
            air&=free;for(ulong w;(w=(air|air<<1|air>>1)&free)!=air;)air=w;ulong s=free&~air;if(s!=0)sum+=HoleCost*Pop(s&~(s<<1)&~shut);shut=s;if(sum>far)return outline=sum;
        }
        if(sum>far)return outline=sum;
        for(int x=0;x<W;x++){int y=h-1;while(y>=low&&(real[y]>>x&1)==0)y--;if(y<low)continue;if(last>=0)rag+=Math.Abs(last-y);last=y;}
        return outline=sum+RagCost*rag;
    }
    // What the eye follows inside the box: fewer separate level seams between kinds, more of them running
    // from wall to wall, and blocks with four corners.
    readonly ulong[] seam=new ulong[PH0+1];
    int Seams(int h)
    {
        int n=groups.Length,parts=0,cuts=0,nooks=0;Array.Clear(seam,0,h+1);
        for(int i=0;i<n;i++)
        {
            var b=pb[i]!;int x=px[i],y=py[i],last=b.H-1;var r=b.R;ulong up=0;if(b.Nooks<0)b.Nooks=Corners(r)-4;nooks+=b.Nooks;
            for(int k=0;k<=last;k++){ulong m=r[k];seam[y+k]|=(m^up)<<x;up=m;}seam[y+last+1]|=up<<x;
        }
        for(int y=1;y<h;y++){ulong q=seam[y];parts+=Pop(q&~(q<<1));if(q==full)cuts++;}
        return seamCost*parts-cutCost*cuts+nookCost*nooks;
    }
    // Extra patches of a category: 0 when everything of one sort forms a single area. Unsorted items do not count.
    ulong[] sorts=new ulong[0];
    void Sort()
    {
        var all=new Dictionary<string,ulong>(StringComparer.Ordinal);
        for(int i=0;i<groups.Length;i++)
        {
            string c=groups[i].Items[0].PrimaryCategory;if(string.IsNullOrEmpty(c)||c=="~unknown")continue;
            c=c=="FIREARM"||c=="MELEE_WEAPON"?"WEAPON":c=="BASIC_MATERIAL"?"MATERIAL":c=="MED"?"MEDICAL":c;
            all.TryGetValue(c,out ulong m);all[c]=m|1UL<<i;
        }
        var l=new List<ulong>();foreach(ulong m in all.Values)if((m&m-1)!=0)l.Add(m);sorts=l.ToArray();
    }
    int Strays()
    {
        int c=0;
        foreach(ulong all in sorts)
        {
            ulong rest=all;while(true)
            {
                ulong front=rest&(ulong)-(long)rest;rest&=~front;
                while(front!=0&&rest!=0){int i=Tz(front);front&=front-1;for(ulong q=rest;q!=0;q&=q-1){int j=Tz(q);if(Touch(i,j)){front|=1UL<<j;rest&=~(1UL<<j);}}}
                if(rest==0)break;c++;
            }
        }
        return c;
    }
    // Every second copy searches for shape alone and is judged by the full score at the end: what one way misses, the other finds.
    int zoneCost=ZoneCost,seamCost=SeamCost,cutCost=CutCost,nookCost=NookCost;bool Shapely=>(copy&1)==1;const int Hot=60,CoolTo=271,BackTo=400;
    // Two full rectangles that share a side, or have the same size, can trade places: the outline stays as it is.
    void Gather()
    {
        int n=groups.Length,bad=0;if(!Shapely&&(sorts.Length==0||n>60))return;var x0=new List<int>();var y0=new List<int>();var x1=new List<int>();var y1=new List<int>();var box=new List<(int X,int Y,int R,int B,ulong M)>();
        void Load(){bad=0;for(int i=0;i<n;i++){px[i]=bx0[i];py[i]=by0[i];var b=pb[i]=bb0[i];right[i]=px[i]+b.W;bottom[i]=py[i]+b.H;bad+=b.Bad+b.Tail;}Fill();}
        void Move(ulong m,int dx,int dy){for(;m!=0;m&=m-1){int i=Tz(m);px[i]+=dx;right[i]+=dx;py[i]+=dy;bottom[i]+=dy;}}
        if(right.Length<n){right=new int[n];bottom=new int[n];byTop=new int[n];}Load();if(Shapely){zoneCost=ZoneCost;seamCost=SeamCost;cutCost=CutCost;nookCost=NookCost;bestKey[12]=int.MaxValue;Weigh(bad,int.MaxValue);Load();}if(sorts.Length==0||n>60)return;
        for(int pass=0;pass<20;pass++)
        {
            int was=Strays();if(was==0)return;token.ThrowIfCancellationRequested();box.Clear();x0.Clear();y0.Clear();x1.Clear();y1.Clear();
            for(int i=0;i<n;i++){if(!x0.Contains(px[i]))x0.Add(px[i]);if(!x1.Contains(right[i]))x1.Add(right[i]);if(!y0.Contains(py[i]))y0.Add(py[i]);if(!y1.Contains(bottom[i]))y1.Add(bottom[i]);}
            foreach(int y in y0)foreach(int b in y1)if(b>y)
            {
                ulong row=0;for(int i=0;i<n;i++)if(py[i]>=y&&bottom[i]<=b)row|=1UL<<i;if(row==0)continue;
                foreach(int x in x0)foreach(int r in x1)if(r>x)
                {
                    ulong m=0;int cells=0;for(ulong q=row;q!=0;q&=q-1){int i=Tz(q);if(px[i]>=x&&right[i]<=r){m|=1UL<<i;cells+=groups[i].Area;}}
                    if(cells==(r-x)*(b-y))box.Add((x,y,r,b,m));
                }
            }
            bool gain=false;
            for(int a=0;a<box.Count&&!gain;a++)for(int c=0;c<box.Count&&!gain;c++)
            {
                var A=box[a];var C=box[c];int w=A.R-A.X,h=A.B-A.Y,v=C.R-C.X,g=C.B-C.Y,ax,ay,cx,cy;
                if(A.R==C.X&&A.Y==C.Y&&h==g){ax=v;cx=-w;ay=cy=0;}
                else if(A.B==C.Y&&A.X==C.X&&w==v){ay=g;cy=-h;ax=cx=0;}
                else if(a<c&&w==v&&h==g&&(A.M&C.M)==0){ax=C.X-A.X;ay=C.Y-A.Y;cx=-ax;cy=-ay;}
                else continue;
                Move(A.M,ax,ay);Move(C.M,cx,cy);
                if(Strays()<was){int now=bestKey[12];Fill();Weigh(bad,int.MaxValue);gain=bestKey[12]<now;}
                if(!gain){Move(A.M,-ax,-ay);Move(C.M,-cx,-cy);}
            }
            if(!gain)return;Load();
        }
    }
    // real contact, also for shapes that do not fill their box
    bool Touch(int i,int j)
    {
        int l=Math.Max(px[i],px[j]),r=Math.Min(right[i],right[j]),t=Math.Max(py[i],py[j]),b=Math.Min(bottom[i],bottom[j]);if(l>r||t>b||l==r&&t==b)return false;
        var R=pb[i]!.R;var Q=pb[j]!.R;int x=px[i],z=px[j],d=py[i]-py[j];
        for(int k=Math.Max(0,-d-1);k<R.Length&&k+d<=Q.Length;k++)
        {
            int q=k+d;ulong m=q>=0&&q<Q.Length?Q[q]<<z:0,near=m<<1|m>>1;if(q>0)near|=Q[q-1]<<z;if(q+1<Q.Length)near|=Q[q+1]<<z;if((R[k]<<x&near)!=0)return true;
        }
        return false;
    }
    static int Corners(ulong[] r)
    {
        int c=0;ulong up=0;for(int k=0;k<=r.Length;k++){ulong m=k<r.Length?r[k]:0,a=up,b=m;c+=Pop((a^a<<1)^(b^b<<1))+Pop(a&~(a<<1)&(b<<1)&~b)+Pop(~a&(a<<1)&b&~(b<<1));up=m;}return c;
    }
    int seams=int.MinValue,zones=int.MinValue;
    int beside;
    void Finish()
    {
        int h=0;for(int i=0;i<groups.Length;i++)h=Math.Max(h,bottom[i]);key[11]=beside;
        key[12]=outline+(zoneCost==0?0:zoneCost*Strays())+Seams(h)+Styles(h)+LineCost*key[4]+JoinCost*key[5]+FineCost*key[6];
    }
    // What the chosen shapes themselves cost, and how deep the big things lie.
    int Styles(int h)
    {
        int cost=0;long deep=0,all=0;for(int i=0;i<groups.Length;i++){var b=pb[i]!;var g=groups[i];if(b.Bent)cost+=BentCost+Math.Min(60,g.Area/5);if(b.Turned)cost+=TurnCost;if(g.Anchor){deep+=(long)g.Area*(2*py[i]+b.H);all+=g.Area;}}
        return cost+(all==0?0:(int)(AnchorCost*deep/(all*h)));
    }
    const int DeepShare=60,FarWait=3,Squeeze=60,SkipShare=10,OddShare=30,OddCost=4,FlowShare=40;
    const int HoleCost=128,DentCost=64,StripCost=20,RagCost=4,FallCost=80,RowCost=2,LineCost=8,JoinCost=10,BentCost=40,SeamCost=9,CutCost=18,NookCost=4,AnchorCost=20,FineCost=3,TurnCost=30,ZoneCost=14;
    void Fill()
    {
        Array.Clear(real,0,real.Length);
        for(int i=0;i<groups.Length;i++){var b=pb[i]!;int x=px[i],y=py[i];for(int k=0;k<b.H;k++)real[y+k]|=b.R[k]<<x;}
    }
    readonly int[] bandOf=new int[66],bandTop=new int[66],bandNew=new int[66],bandRank=new int[66],segOf=new int[66],segLeft=new int[66],segNew=new int[66],segRank=new int[66];
    // Slabs between two horizontal cuts can trade places freely: full ones on top, tallest items first, then the longest lines.
    // Inside a slab that is not full, the pieces between two vertical cuts line up from deep to shallow.
    bool Arrange()
    {
        int n=groups.Length,h=0;ulong crossed=0;bool any=false;
        for(int i=0;i<n;i++){int y=py[i],b=y+pb[i]!.H;h=Math.Max(h,b);if(b-y>1)crossed|=Ones(b-y-1)<<(y+1);}
        int count=0;bandTop[0]=0;for(int y=0;y<h;y++){if(y>0&&(crossed>>y&1)==0){count++;bandTop[count]=y;}bandOf[y]=count;}count++;bandTop[count]=h;
        for(int k=0;k<count;k++)
        {
            int top=bandTop[k],end=bandTop[k+1];bool whole=true;ulong used=0;for(int y=top;y<end;y++){whole&=(real[y]&full)==full;used|=real[y];}
            int tall=0,anchor=0;for(int i=0;i<n;i++)if(bandOf[py[i]]==k){tall=Math.Max(tall,pb[i]!.ItemH);if(groups[i].Anchor)anchor=1;}
            bandRank[k]=whole?1<<28|tall<<8|anchor<<7|Math.Min(63,end-top):(64-Lead(used))<<16|tall<<8|anchor<<7|Math.Min(63,end-top);
            if(!whole)any|=Pieces(k,top,end);
        }
        bool moved=false;for(int k=0;k<count;k++){int at=0;for(int j=0;j<count;j++)if(j!=k&&(bandRank[j]>bandRank[k]||bandRank[j]==bandRank[k]&&j<k))at+=bandTop[j+1]-bandTop[j];bandNew[k]=at;moved|=at!=bandTop[k];}
        if(moved)for(int i=0;i<n;i++){int k=bandOf[py[i]];py[i]+=bandNew[k]-bandTop[k];}
        if(moved||any)Fill();return moved||any;
    }
    bool Pieces(int band,int top,int end)
    {
        int n=groups.Length;ulong crossed=0,used=0;for(int y=top;y<end;y++)used|=real[y];
        for(int i=0;i<n;i++)if(bandOf[py[i]]==band&&pb[i]!.W>1)crossed|=Ones(pb[i]!.W-1)<<(px[i]+1);
        int count=0;segLeft[0]=0;for(int x=0;x<W;x++){if(x>0&&(crossed>>x&1)==0){count++;segLeft[count]=x;}segOf[x]=count;}count++;segLeft[count]=W;if(count<2)return false;
        for(int k=0;k<count;k++)
        {
            ulong m=Ones(segLeft[k+1]-segLeft[k])<<segLeft[k];int deep=0,cells=0;for(int y=top;y<end;y++){int c=Pop(real[y]&m);cells+=c;if(c>0)deep=y+1-top;}int blank=Math.Min(1023,deep*(segLeft[k+1]-segLeft[k])-cells);segRank[k]=cells==0?0:deep<<20|(1023-blank)<<10|Math.Min(1023,cells);
        }
        bool moved=false;for(int k=0;k<count;k++){int at=0;for(int j=0;j<count;j++)if(j!=k&&(segRank[j]>segRank[k]||segRank[j]==segRank[k]&&j<k))at+=segLeft[j+1]-segLeft[j];segNew[k]=at;moved|=at!=segLeft[k]&&segRank[k]>0;}
        if(!moved)return false;
        for(int i=0;i<n;i++)if(bandOf[py[i]]==band){int k=segOf[px[i]];px[i]+=segNew[k]-segLeft[k];}
        return true;
    }
    // Close gaps: whole groups slide left, then up, while the cells are free.
    bool Settle(bool keep=true)
    {
        bool any=false;
        int n=groups.Length;if(keep){Array.Copy(px,ox,n);Array.Copy(py,oy,n);}
        bool moved=true;for(int pass=0;moved&&pass<8;pass++)
        {
            moved=false;
            for(int i=0;i<n;i++)
            {
                var b=pb[i]!;for(;;)
                {
                    int x=px[i],y=py[i];
                    if(b.Kind!=2)
                    {
                        // a grid never widens downwards: the cells beside it and above its top row decide
                        bool side=x>0;for(int k=0;k<b.H&&side;k++)side=((real[y+k]|blocked[y+k])>>(x-1)&1)==0;
                        if(!side&&(y==0||((real[y-1]|blocked[y-1])&(b.R[0]<<x))!=0))break;
                    }
                    Lift(b,x,y);
                    if(x>0&&Free(b,x-1,y)){px[i]=x-1;moved=true;Drop(b,x-1,y);continue;}
                    if(y>0&&Free(b,x,y-1)){py[i]=y-1;moved=true;Drop(b,x,y-1);continue;}
                    Drop(b,x,y);break;
                }
            }
            any|=moved;
        }
        return any;
    }
    void Lift(Block b,int x,int y){for(int k=0;k<b.H;k++){real[y+k]&=~(b.R[k]<<x);}}
    void Drop(Block b,int x,int y){for(int k=0;k<b.H;k++){real[y+k]|=b.R[k]<<x;}}
    bool Free(Block b,int x,int y){for(int k=0;k<b.H;k++)if(((real[y+k]|blocked[y+k])&(b.R[k]<<x))!=0)return false;return true;}
    void Space()
    {
        int n=groups.Length,h=0,single=0;Array.Clear(gbox,0,gbox.Length);
        for(int i=0;i<n;i++){var b=pb[i]!;h=Math.Max(h,py[i]+b.H);single+=b.Single;if(b.Kind==2)for(int k=0;k<b.H;k++)gbox[py[i]+k]|=b.Box[k]<<px[i];}
        key[7]=h;for(int y=PH-1;y>=h;y--){bool f=false;foreach(var q in p.Fixed)if(q.Y+q.Mask.Height>y)f=true;if(f){h=y+1;break;}}
        key[0]=single;key[1]=h;
        // free cells that reach the bottom
        Array.Clear(reach,0,reach.Length);for(int y=h;y<PH;y++)reach[y]=~(real[y]|blocked[y])&full;if(h>=PH)reach[PH-1]=~(real[PH-1]|blocked[PH-1])&full;
        bool grow=true;while(grow)
        {
            grow=false;for(int y=PH-1;y>=0;y--)
            {
                ulong f=~(real[y]|blocked[y])&full,v=reach[y]|(y+1<PH?reach[y+1]:0)|(y>0?reach[y-1]:0);v&=f;
                for(ulong w;(w=(v|v<<1|v>>1)&f)!=v;)v=w;
                if(v!=reach[y]){reach[y]=v;grow=true;}
            }
        }
        int e=0,big=0,parts=1;
        for(int y=0;y<h;y++)
        {
            ulong q=~(real[y]|blocked[y]|reach[y]|gbox[y])&full;
            while(q!=0)
            {
                // one enclosed patch at a time
                int size=Patch(y,q&(ulong)-(long)q);parts++;e+=size;if(size>=4&&size<=12)big+=size;q=~(real[y]|blocked[y]|reach[y]|gbox[y])&full;
            }
        }
        key[2]=big;key[3]=e;key[8]=parts;
        int minx=W,maxx=0,miny=PH,edge=0;for(int y=0;y<PH;y++){ulong f=~(real[y]|blocked[y]|gbox[y])&full;if(f==0)continue;miny=Math.Min(miny,y);minx=Math.Min(minx,Tz(f));maxx=Math.Max(maxx,64-Lead(f));}
        edge=miny==PH?0:maxx-minx+PH-miny;key[9]=edge;
    }
    int Patch(int y0,ulong seed)
    {
        var part=patch;Array.Clear(part,0,part.Length);part[y0]=seed;bool grow=true;
        while(grow)
        {
            grow=false;for(int y=0;y<PH;y++)
            {
                ulong f=~(real[y]|blocked[y]|reach[y]|gbox[y])&full,v=(part[y]|(y+1<PH?part[y+1]:0)|(y>0?part[y-1]:0))&f;
                for(ulong w;(w=(v|v<<1|v>>1)&f)!=v;)v=w;if(v!=part[y]){part[y]=v;grow=true;}
            }
        }
        int size=0;for(int y=0;y<PH;y++){size+=Pop(part[y]);reach[y]|=part[y];}return size;
    }
    // Layers 4 and 5 plus category neighbours, on group boxes.
    int[] right=new int[0],bottom=new int[0],byTop=new int[0];
    void Shape()
    {
        int n=groups.Length;if(right.Length<n){right=new int[n];bottom=new int[n];byTop=new int[n];}for(int i=0;i<n;i++){right[i]=px[i]+pb[i]!.W;bottom[i]=py[i]+pb[i]!.H;}
        key[6]=Alone()+Gaps()+Inverted();
    }
    // Single things: patches of them, and those with a row to themselves.
    int Alone()
    {
        int n=groups.Length,scatter=0,alone=0;ulong unseen=0;for(int i=0;i<n;i++)if(groups[i].N==1)unseen|=1UL<<i;
        for(ulong q=unseen;q!=0;q&=q-1)
        {
            int i=Tz(q);bool own=true;for(int j=0;j<n&&own;j++)if(j!=i&&bottom[j]>py[i]&&bottom[i]>py[j])own=false;if(own)alone++;
        }
        while(unseen!=0)
        {
            scatter++;ulong front=unseen&(ulong)-(long)unseen;unseen&=~front;
            while(front!=0){int i=Tz(front);front&=front-1;for(ulong q=unseen;q!=0;q&=q-1){int j=Tz(q);if(Beside(i,j)){front|=1UL<<j;unseen&=~(1UL<<j);}}}
        }
        return Math.Max(0,scatter-1)+alone;
    }
    // Taller things under lower ones.
    int Inverted()
    {
        int n=groups.Length,inv=0;for(int i=0;i<n;i++){int j=i-1;while(j>=0&&py[byTop[j]]>py[i]){byTop[j+1]=byTop[j];j--;}byTop[j+1]=i;}
        for(int a=1;a<n;a++)
        {
            int i=byTop[a],low=-1,above=-1,x=px[i],r=right[i],y=py[i];
            for(int c=0;c<a;c++){int j=byTop[c];if(bottom[j]<=y&&px[j]<r&&x<right[j]&&(bottom[j]>low||bottom[j]==low&&j<above)){low=bottom[j];above=j;}}
            if(above>=0&&pb[i]!.ItemH>pb[above]!.ItemH)inv++;
        }
        return inv;
    }
    int Near(){int c=0;for(int i=1;i<groups.Length;i++)for(int j=0;j<i;j++)if((groups[i].CatMask&groups[j].CatMask)!=0&&Beside(i,j))c++;return c;}
    int Gaps()
    {
        int c=0;
        for(int i=0;i<groups.Length;i++)
        {
            var b=pb[i]!;int X=px[i],Y=py[i];
            if(b.Kind!=2)
            {
                // inside a grid items touch their left neighbour, so only the first column can have a gap
                if(X>0)for(int r=0;r<b.H;r+=b.ItemH){bool free=true;for(int k=0;k<b.ItemH&&free;k++)free=((real[Y+r+k]|blocked[Y+r+k])>>(X-1)&1)==0;if(free)c++;}
                continue;
            }
            for(int k=0;k<b.N;k++)
            {
                b.Slot(k,out int dx,out int dy,out int o);int x=X+dx-1,y=Y+dy;if(x<0)continue;
                var m=b.Masks[o];if(((real[y]|blocked[y])>>(x+Tz(m[0]))&1)!=0)continue;bool ok=true;
                for(int r=0;r<m.Length&&ok;r++)if(((real[y+r]&~(m[r]<<(x+1))|blocked[y+r])&(m[r]<<x))!=0)ok=false;
                if(ok)c++;
            }
        }
        return c;
    }
    bool Beside(int i,int j)
    {
        int l=Math.Max(px[i],px[j]),r=Math.Min(right[i],right[j]),t=Math.Max(py[i],py[j]),b=Math.Min(bottom[i],bottom[j]);
        return l<r&&t==b||t<b&&l==r;
    }
    bool Bent(){foreach(var b in bb0)if(b.Bent)return true;return false;}
    bool Perfect(int[] k)=>!eye&&k[3]==0&&k[4]==0&&k[5]==0&&k[6]==0;
    // ---- driver ------------------------------------------------------------------------------------------------
    Placement[] Output()
    {
        var r=new List<Placement>(p.Items.Count);
        for(int i=0;i<bestGroups.Length;i++){var g=bestGroups[i];var b=bb0[i];for(int k=0;k<g.N;k++){b.Slot(k,out int x,out int y,out int q);var it=g.Items[k];var o=it.Orientations[q];r.Add(new Placement(it.StableId,bx0[i]+x,by0[i]+y,o.GameOrientation,o.Mask,it.PrimaryCategory,o.Rotated));}}
        r.Sort((a,b)=>string.CompareOrdinal(a.StableId,b.StableId));return r.ToArray();
    }
    void Prepare(int t)
    {
        style=t;rise=(t&1)==1?RiseCost/3:RiseCost;
        foreach(var g in groups)foreach(var b in g.Blocks)
        {
            int s=(t&3)==0?g.ItemH*TallWeight+Math.Min(g.Area,120):(t&3)==1?Math.Min(g.Area,200)*2:(t&3)==2?b.H*30+g.ItemH*10:b.Top*20+g.ItemH*10;
            if(b.Full)s+=25;s-=b.Rows*3+(b.Bad+b.Tail)*(eye&&loose?tidy/4:tidy);if(g.Gun)s+=60;
            if(t>=4)s+=(int)((((ulong)(b.Group+1)*0x9E3779B97F4A7C15UL)^((ulong)(t*131+b.W)*0xC2B2AE3D27D4EB4FUL))*0xD6E8FEB86659FD93UL>>58);b.S=s;
        }
    }
    // One descent with a step limit. True when it searched everything there is.
    bool Run(int t,int e,int slack,long steps)
    {
        token.ThrowIfCancellationRequested();invBound=levelAny&&levelKey[5]==0&&bound==levelKey[4]+1?levelKey[6]+1:int.MaxValue;
        for(int y=0;y<PH;y++){occ[y]=blocked[y];box[y]=0;}
        Prepare(t);salt+=0x632BE59BD9B4E019UL;stop=false;nodes=0;limit=steps;found=0;Info.Tries++;
        Array.Clear(col,0,64);Dfs(0,allGroups,slack,Math.Min(e,slack),0,0,0,open?0:HL);Info.Nodes+=nodes;return !stop;
    }
    int[] keepOrder=new int[0];
    bool Rest(int t,int part,int e,int slack,long steps)
    {
        token.ThrowIfCancellationRequested();int n=groups.Length;if(keepOrder.Length<n)keepOrder=new int[n];
        for(int i=0;i<n;i++){int j=i-1;while(j>=0&&(by0[keepOrder[j]]>by0[i]||by0[keepOrder[j]]==by0[i]&&bx0[keepOrder[j]]+bb0[keepOrder[j]].Fx>bx0[i]+bb0[i].Fx)){keepOrder[j+1]=keepOrder[j];j--;}keepOrder[j+1]=i;}
        invBound=int.MaxValue;for(int y=0;y<PH;y++){occ[y]=blocked[y];box[y]=0;}Array.Clear(col,0,64);
        Prepare(t);salt+=0x632BE59BD9B4E019UL;stop=false;nodes=0;limit=steps;found=0;Info.Tries++;int m=Math.Max(1,Math.Min(n-2,n*part/8)),bad=0,deep=0;ulong rem=allGroups;
        for(int q=0;q<m;q++)
        {
            int i=keepOrder[q];var b=bb0[i];int x=bx0[i],y=by0[i];if(y+b.H>HL)return false;for(int k=0;k<b.H;k++){occ[y+k]|=b.R[k]<<x;if(b.Kind==2)box[y+k]|=b.Box[k]<<x;}
            px[i]=x;py[i]=y;pb[i]=b;rem&=~(1UL<<i);bad+=b.Bad+b.Tail;deep=Math.Max(deep,y+b.H);int mark=(y+b.H)<<8|(255-b.ItemH);for(int k=0;k<b.W;k++)if(mark>col[x+k])col[x+k]=mark;
        }
        for(int y=0;y<PH;y++)box[y]&=~occ[y];
        Dfs(0,rem,slack,Math.Min(e,slack),m,bad,0,open?deep:HL);Info.Nodes+=nodes;return !stop;
    }
    uint seed;int Next(int n){seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;return (int)(seed%(uint)n);}
    // ---- third construction: an order of groups and a shape for each; every group takes the first free place ------------
    // Small random changes, kept by the look of the finished outline, worse ones less and less often.
    int[] seq=new int[0],seqWas=new int[0],side=new int[0],sideWas=new int[0];Block[] pick=new Block[0],pickWas=new Block[0];readonly Dictionary<long,Block?> bentShapes=new();
    // With no layout yet it looks for one: the less is left over, the better the order.
    const int Unfit=1000000;
    bool flat;// nothing left to improve, so nobody else needs to go on
    IEnumerable<bool> Anneal(int work)
    {
        bool seek=!bestAny;int n=groups.Length;if(n<2||!seek&&Perfect(bestKey)){flat=!seek;yield break;}
        if(seek)
        {
            foreach(var g in groups)if(g.Blocks.Length==0)yield break;
            for(int i=0;i<Keys;i++)bestKey[i]=Unfit;bestKey[0]=p.Items.Count;bx0=new int[n];by0=new int[n];bb0=new Block[n];lowest=hmin;for(int i=0;i<n;i++){bb0[i]=groups[i].Blocks[0];by0[i]=-groups[i].Area;}
        }
        seq=new int[n];seqWas=new int[n];side=new int[n];sideWas=new int[n];pick=new Block[n];pickWas=new Block[n];eye=true;
        for(int i=0;i<n;i++){seq[i]=i;pick[i]=bb0[i];}
        Array.Sort(seq,(a,b)=>by0[a]!=by0[b]?by0[a].CompareTo(by0[b]):(bx0[a]+bb0[a].Fx).CompareTo(bx0[b]+bb0[b].Fx));
        // the least any layout of a given height costs: its blanks lie beside the rows or under the last one
        least=new int[PH+1];for(int h=0;h<=PH;h++){int b=Math.Max(0,caps[h]-area);least[h]=RowCost*W*h+Math.Min(StripCost*b,FallCost*b/W-h);}
        past=new ulong[n][];next=new ulong[n][];for(int i=0;i<n;i++){past[i]=new ulong[PH];next[i]=new ulong[PH];}pastX=new int[n];pastY=new int[n];pastH=new int[n];pastB=new Block[n];nextX=new int[n];nextY=new int[n];nextH=new int[n];known=false;again=0;
        int now=Try(int.MaxValue),seen=now;if(now<Unfit)Accept(now);var bestSeq=(int[])seq.Clone();var bestPick=(Block[])pick.Clone();var bestSide=(int[])side.Clone();pinX=new int[n];pinY=new int[n];pinXWas=new int[n];pinYWas=new int[n];int told=int.MaxValue,was=bestKey[12],calm=0;int len=Round,edge=len;double heat=Hot,cool=1-CoolTo/100.0/len;
        int size=n*Math.Max(6,hmin),patience=Math.Max(1,Math.Min(MostWait,Calm/size));// small boxes are quick, so they may go on longer without a gain
        int ideal=RowCost*W*hmin,top=seen;var topSeq=(int[])seq.Clone();var topPick=(Block[])pick.Clone();var topSide=(int[])side.Clone();int tries=seek?15000:Math.Max(Slow,Math.Min(effort*Math.Min(MostTries,CellTries/(W*Math.Max(6,hmin))),(int)((long)work/n*30/Math.Max(30,PH))));
        // twice as long while a lower layout is not ruled out
        for(int k=0;k<(!seek&&bestKey[7]>hmin?tries*2:tries)&&bestKey[12]>ideal;k++)
        {
            if(k==edge)
            {
                bool gain=bestKey[12]<was;calm=gain?0:calm+1;was=bestKey[12];heat=Hot;known=false;roof=99;
                if(meet==null||seek){if(calm>=patience&&!seek)break;}
                else{meet.Tell(bestKey[12],seen==told?int.MaxValue:told=seen,Shapely?1:0,patience+(bestKey[7]>hmin?Math.Min(Taller,TallerBy/size)*(bestKey[7]>hmin+1?FarWait:1):0),Math.Min(More,MoreBy/size));yield return true;if(meet.Answer)break;}
                if(gain){Array.Copy(topSeq,seq,n);Array.Copy(topPick,pick,n);Array.Copy(topSide,side,n);now=seen=top;}
                else
                {
                    // from scratch: another order, bigger kinds more often first, and every group in any of its shapes
                    told=int.MaxValue;
                    if(!seek&&bestKey[7]>hmin&&Next(100)<Squeeze){roof=bestKey[7]-1;if(roof>hmin&&Next(100)<DeepShare)roof=hmin+Next(roof-hmin);if(Next(2)==0)Scratch();}
                    else if(seek||Next(100)>=Struct||!Descend())Scratch();
                    now=seen=int.MaxValue;
                }
                Array.Copy(seq,bestSeq,n);Array.Copy(pick,bestPick,n);Array.Copy(side,bestSide,n);
                // a box that stays untidy needs slower cooling, not more starts
                len=!seek&&(meet==null?bestKey[12]:meet.Best[Shapely?1:0])>ideal+Wide?Slow:Round;edge=k+len;cool=1-CoolTo/100.0/len;
            }
            heat*=cool;if((k&63)==0)token.ThrowIfCancellationRequested();
            Array.Copy(seq,seqWas,n);Array.Copy(pick,pickWas,n);Array.Copy(side,sideWas,n);int kind=Next(8);again=0;if(Next(100)<SideShare){int i=Next(n);side[i]=Spot();if(Next(2)==0)kind=8;}
            if(kind<2){int a=Next(n),b=Next(2)==0?Next(n):Math.Min(n-1,a+1+Next(3));(seq[a],seq[b])=(seq[b],seq[a]);}
            else if(kind==8){}
            else if(kind<4){int a=Next(n),b=Next(n),v=seq[a];if(a<b)Array.Copy(seq,a+1,seq,a,b-a);else Array.Copy(seq,b,seq,b+1,a-b);seq[b]=v;}
            else
            {
                int i=Next(n);var g=groups[i];Block? b=Other(i);
                if(b==null||b==pick[i]||b.Single>pick[i].Single){Array.Copy(sideWas,side,n);continue;}pick[i]=b;if(kind>6){int a=Next(n),c=Next(n);(seq[a],seq[c])=(seq[c],seq[a]);}
            }
            // often others must change along with the first: let a few take the shape that touches most where they land
            if(Next(8)==0)for(int q=0;q<3;q++){int i=Next(n);if(!groups[i].Gun)again|=1UL<<i;}
            // the most that would be accepted is drawn first, so a try can stop as soon as it is over
            int most=now==int.MaxValue?now:now+(int)(heat*Less(Next(1<<16)+1)),e=Try(most);
            if(e<seen){seen=e;Array.Copy(seq,bestSeq,n);Array.Copy(pick,bestPick,n);Array.Copy(side,bestSide,n);if(e<top){top=e;Array.Copy(seq,topSeq,n);Array.Copy(pick,topPick,n);Array.Copy(side,topSide,n);}}
            if(seek&&bestAny)yield break;
            if(e<=most&&e<int.MaxValue){now=e;Accept(e);}else if(e<=most){now=e;known=false;}else{Array.Copy(seqWas,seq,n);Array.Copy(pickWas,pick,n);Array.Copy(sideWas,side,n);}
            if(k%BackTo==BackTo-1){Array.Copy(bestSeq,seq,n);Array.Copy(bestPick,pick,n);Array.Copy(bestSide,side,n);now=seen;known=false;}
        }
        roof=99;if(!seek)Polish();
    }
    // Everything stays where it is except a few neighbours, which are taken out and put back last in another way.
    int[] pinX=new int[0],pinY=new int[0],pinXWas=new int[0],pinYWas=new int[0];
    bool Clear(Block b,int x,int y){for(int k=0;k<b.H;k++)if((occ[y+k]&(b.R[k]<<x))!=0)return false;return true;}
    int Spot(){int k=Next(100);return k<Tight?4:k<Tight+Low?5:k%3;}const int Low=25,Tight=5,SideShare=15;
    void Mend()
    {
        int n=groups.Length,some=Math.Min(n-1,2+Next(4)),a=Next(n),q=0;ulong loose=1UL<<seq[a];Array.Copy(pinX,pinXWas,n);Array.Copy(pinY,pinYWas,n);
        // the nearest ones to the first, now and then any
        for(int k=1;k<some;k++)
        {
            int pickd=-1,near=int.MaxValue;
            if(Next(5)==0){pickd=Next(n);if((loose>>seq[pickd]&1)!=0)continue;}
            else for(int j=0;j<n;j++)
            {
                if((loose>>seq[j]&1)!=0)continue;var A=pastB[a];var B=pastB[j];
                int dx=Math.Max(0,Math.Max(pastX[j]-pastX[a]-A.W,pastX[a]-pastX[j]-B.W)),dy=Math.Max(0,Math.Max(pastY[j]-pastY[a]-A.H,pastY[a]-pastY[j]-B.H)),d=(dx+dy)*8+Next(12);if(d<near){near=d;pickd=j;}
            }
            loose|=1UL<<seq[pickd];
        }
        for(int j=0;j<n;j++){int i=seqWas[j];if((loose>>i&1)!=0)continue;seq[q++]=i;pick[i]=pastB[j];side[i]=3;pinX[i]=pastX[j];pinY[i]=pastY[j];}
        int start=q;for(int j=0;j<n;j++){int i=seqWas[j];if((loose>>i&1)==0)continue;seq[q++]=i;side[i]=Spot();if(Next(2)==0){var b=Other(i);if(b!=null&&b.Single<=pick[i].Single)pick[i]=b;}}
        for(int j=n-1;j>start;j--){int r=start+Next(j-start+1);(seq[j],seq[r])=(seq[r],seq[j]);}
    }
    Block? Other(int i){var g=groups[i];return Next(2)==0?(!g.Gun&&g.N>3&&g.Area==g.N&&Next(2)==0?Stream:g.N>1&&(g.Gun||g.Area>g.N)&&Next(100)<FlowShare?Flowing(g):Odd(g)):g.All.Length==0?null:g.All[Next(g.All.Length)];}
    void Polish()
    {
        int n=groups.Length;if(n<3)return;var at=(int[])seq.Clone();for(int i=0;i<n;i++)at[i]=i;Array.Sort(at,(a,b)=>by0[a]!=by0[b]?by0[a].CompareTo(by0[b]):(bx0[a]+bb0[a].Fx).CompareTo(bx0[b]+bb0[b].Fx));
        void Back(){for(int q=0;q<n;q++){int i=at[q];seq[q]=i;pick[i]=bb0[i];side[i]=3;pinX[i]=bx0[i];pinY[i]=by0[i];}known=false;again=0;}
        Back();int now=Try(int.MaxValue);if(now>=Unfit)return;Accept(now);double heat=PolishHeat;
        for(int k=0;k<PolishTries;k++)
        {
            if((k&63)==0)token.ThrowIfCancellationRequested();heat=PolishHeat*(1-(double)(k%PolishTurn)/PolishTurn);if(k%PolishTurn==0&&k>0){Back();now=Try(int.MaxValue);if(now>=Unfit)return;Accept(now);}
            Array.Copy(seq,seqWas,n);Array.Copy(pick,pickWas,n);Array.Copy(side,sideWas,n);Mend();
            int most=now+(int)(heat*Less(Next(1<<16)+1)),e=Try(most);
            if(e<=most&&e<Unfit){now=e;Accept(e);}else{Array.Copy(seqWas,seq,n);Array.Copy(pickWas,pick,n);Array.Copy(sideWas,side,n);Array.Copy(pinXWas,pinX,n);Array.Copy(pinYWas,pinY,n);}
        }
    }
    const int PolishHeat=10;
    // Another start from the first search: a short descent in a random style, not at the lowest height alone.
    bool Descend()
    {
        int n=groups.Length;foreach(var b in bb0)if(b.Single>groups[b.Group].Best)return false;
        levelAny=false;bound=99;invBound=int.MaxValue;loose=Next(2)==0;want=StructWant;int keep=lowest;HL=Math.Min(PH,lowest+Next(3));int slack=caps[HL]-area;Run(4+Next(4000),Next(2)==0?3:20,slack,StructSteps);loose=false;
        if(!levelAny){levelAny=true;Array.Copy(bestKey,levelKey,Keys);return false;}
        Array.Copy(sx,pastX,n);Array.Copy(sy,pastY,n);for(int i=0;i<n;i++){seq[i]=i;side[i]=0;pick[i]=sb[i];}if(Cmp(levelKey,bestKey)<0)Keep();
        Array.Sort(seq,(a,b)=>pastY[a]!=pastY[b]?pastY[a].CompareTo(pastY[b]):(pastX[a]+pick[a].Fx).CompareTo(pastX[b]+pick[b].Fx));return true;
    }
    const int Struct=70,StructWant=100,StructSteps=3000;
    void Scratch()
    {
        int n=groups.Length;var rank=new int[n];for(int i=0;i<n;i++){seq[i]=i;side[i]=0;var g=groups[i];rank[i]=-g.Area*(20+Next(200));for(int q=0;q<9&&g.All.Length>0;q++){var b=g.All[Next(g.All.Length)];if(g.Gun&&b.Single>g.Best)continue;pick[i]=b;break;}}
        Array.Sort(seq,(a,b)=>rank[a]!=rank[b]?rank[a].CompareTo(rank[b]):a.CompareTo(b));
    }
    int cap;int[] least=new int[0];ulong again;readonly Dictionary<int,int[]> steps=new();
    // -ln(v/65536) from plain arithmetic only, so every runtime takes the same decisions
    static double Less(int v)
    {
        double sum=0;while(v<=32768){v<<=1;sum+=0.6931471805599453;}
        double t=(65536.0-v)/(65536.0+v),q=t*t;return sum+2*t*(1+q*(1.0/3+q*(0.2+q*(1.0/7+q/9))));
    }
    // What the current order looked like after each group, so a change late in the order does not start over.
    ulong[][] past=new ulong[0][],next=new ulong[0][];int[] pastX=new int[0],pastY=new int[0],pastH=new int[0];Block[] pastB=new Block[0];int[] nextX=new int[0],nextY=new int[0],nextH=new int[0];int from,stood;bool known;
    int roof=99;// some rounds only ask whether everything fits into one row less
    int Left(int q){if(bestAny&&roof==99)return int.MaxValue;stuck=q;int left=0;for(;q<groups.Length;q++)left+=groups[seq[q]].Area;return Unfit+left*10;}
    int Sure(int i,Block b)=>LineCost*(b.Bad+b.Tail)+400*b.Single+(b.Bent?BentCost+Math.Min(60,groups[i].Area/5):0)+(b.Turned?TurnCost:0);
    int Try(int most)
    {
        int n=groups.Length,bad=0,first=0,deep=0,q=0;Info.Tries++;if(lent.Count>0)Reuse();
        // what the chosen shapes cost wherever they land; often that alone is already too much
        int sure=-bestKey[0]*400;for(int i=0;i<n;i++)if((again>>i&1)==0){var b=pick[i];sure+=Sure(i,b);}else sure+=groups[i].Gun?groups[i].Best*400:0;
        if(most<Unfit){if(least[hmin]+sure>most)return int.MaxValue;cap=Math.Min(Math.Min(PH,roof),(most-sure)/(RowCost*W));while(least[cap]+sure>most)cap--;}else cap=Math.Min(PH,roof);HL=cap;
        if(known)while(q<sound&&seq[q]==seqWas[q]&&pick[seq[q]]==pickWas[seq[q]]&&side[seq[q]]==sideWas[seq[q]]&&(again>>seq[q]&1)==0)q++;
        from=q;if(q==n)return stood;for(int k=0;k<q;k++){int i=seq[k];px[i]=pastX[k];py[i]=pastY[k];var b=pastB[k];pb[i]=b;bad+=b.Bad+b.Tail;}
        if(q==0)for(int y=0;y<PH;y++)occ[y]=blocked[y];else{deep=pastH[q-1];if(deep>cap)return int.MaxValue;Array.Copy(past[q-1],occ,PH);}
        for(;q<n;q++)
        {
            int i=seq[q];while(first<PH&&occ[first]==full)first++;if((again>>i&1)!=0)Suit(i,first);var b=pick[i];bool put=false;
            if(b==Stream||b.Flow!=0){b=(b.Flow==0?Pour(i,first):Flow(i,first,b.Flow))!;if(b==null)return Left(q);put=true;}
            else if(side[i]==3&&pinY[i]+b.H<=cap&&pinX[i]+b.W<=W&&Clear(b,pinX[i],pinY[i])){Put(i,b,pinX[i],pinY[i]);put=true;}
            else if(side[i]==4)
            {
                int top=int.MinValue,bx=0,at=0;for(int y=first;y+b.H<=cap;y++)
                {
                    ulong f=Fits(b,y);for(ulong c=f&~(f<<1)|f&~(f>>1);c!=0;c&=c-1){int x=Tz(c),v=Touching(b,x,y)-y*3;if(v>top){top=v;bx=x;at=y;}}
                }
                if(top>int.MinValue){Put(i,b,bx,at);put=true;}
            }
            else if(side[i]==5)
            {
                // the lowest place that does not make the layout deeper
                for(int y=Math.Min(deep,cap)-b.H;y>=first;y--){ulong f=Fits(b,y);if(f==0)continue;Put(i,b,Tz(f),y);put=true;break;}
                if(!put)for(int y=Math.Max(first,deep-b.H+1);y+b.H<=cap;y++){ulong f=Fits(b,y);if(f==0)continue;Put(i,b,Tz(f),y);put=true;break;}
            }
            else if(side[i]==2)
            {
                // as far left as it goes, then up
                int bx=99,at=0;for(int y=first;y+b.H<=cap&&bx>0;y++){ulong f=Fits(b,y);if(f!=0&&Tz(f)<bx){bx=Tz(f);at=y;}}if(bx<99){Put(i,b,bx,at);put=true;}
            }
            else for(int y=first;y+b.H<=cap;y++){ulong f=Fits(b,y);if(f==0)continue;Put(i,b,side[i]==1?63-Lead(f):Tz(f),y);put=true;break;}
            if(!put)return Left(q);bad+=b.Bad+b.Tail;deep=Math.Max(deep,py[i]+b.H);nextX[q]=px[i];nextY[q]=py[i];nextH[q]=deep;Array.Copy(occ,next[q],PH);
        }
        // first free place means nothing can still slide left or up here
        for(int y=0;y<PH;y++)real[y]=occ[y]&~blocked[y];int e=Weigh(bad,most);if(open&&e-60<=most&&Arrange()){Settle(false);e=Math.Min(e,Weigh(bad,most));}return e;
    }
    // Single-cell items may run through the free cells like water: each takes the first one that touches the group.
    static readonly Block Stream=new();static readonly int[] Rows0=Enumerable.Range(0,PH0).ToArray(),Rows1=Enumerable.Range(1,PH0).ToArray();static readonly ulong[] NoBox=new ulong[PH0];const int PH0=66;ulong[] near=new ulong[0],wet=new ulong[0];
    Block? Pour(int i,int first)
    {
        var g=groups[i];if(near.Length<PH+2){near=new ulong[PH+2];wet=new ulong[PH+2];}Array.Clear(near,0,PH+2);Array.Clear(wet,0,PH+2);
        int y=first,top=PH,end=0,count=0;ulong all=0;while(y<cap&&(~occ[y]&full)==0)y++;if(y>=cap)return null;near[y]=~occ[y]&full;near[y]&=(ulong)-(long)near[y];
        while(count<g.N)
        {
            while(y<cap&&(near[y]&~occ[y])==0)y++;if(y>=cap)return null;
            ulong c=near[y]&~occ[y];c&=(ulong)-(long)c;occ[y]|=c;wet[y]|=c;all|=c;count++;top=Math.Min(top,y);end=Math.Max(end,y+1);
            near[y]|=(c<<1|c>>1)&full;near[y+1]|=c;if(y>0){near[y-1]|=c;if((c&~occ[y-1])!=0)y--;}
        }
        int x=Tz(all),rows=end-top,at=0,run=0,n=g.N;var b=g.Drops.Count>0?g.Drops.Pop():new Block{Kind=2,Group=i,N=n,ItemH=1,Iw=1,Bad=1,Bent=true,Masks=g.Masks,Pooled=true,Ready=true,Rn=Rows0,R=NoBox,Box=NoBox,Ry=Rows0,Rb=Rows1,Pose0=Zero(g.Items[0])};lent.Add(b);
        b.W=64-Lead(all)-x;b.H=b.Rows=rows;b.Nooks=-1;b.Edge=b.Tail=0;b.Dx=null!;b.R=Sized(b.R,rows);if(b.Rn==Rows0||b.Rn.Length<rows){b.Rn=new int[rows+4];b.Rl=new int[rows+4];b.Rr=new int[rows+4];}
       
        for(int r=0;r<rows;r++)
        {
            ulong m=wet[top+r]>>x;b.R[r]=m;b.Rn[r]=Pop(m);b.Rl[r]=Tz(m);b.Rr[r]=64-Lead(m);run=b.Rn[r]==1?run+1:0;at=Math.Max(at,run);
        }
        b.Fx=Tz(b.R[0]);b.Top=Tz(~(b.R[0]>>b.Fx));if(at>=2)b.Tail=1;px[i]=x;py[i]=top;pb[i]=b;return b;
    }
    // The same for items of any size: one after the other, each into the first free place that touches the group, so a kind
    // can turn a corner or fill what its neighbours leave. Guns go in hooked pairs first; an odd one keeps its normal direction, or turns at a price when that locks in better.
    const int LooseShare=30,PatchCost=25,Mess=6,High=2;
    Block? Flowing(Group g)
    {
        if(g.Flows==null)
        {
            g.Flows=new Block[4];for(int k=0;k<4;k++)g.Flows[k]=new Block{Flow=k+1,Single=g.Best};
            Block Unit(ulong[] r,int w,(int,int,int)[] at)=>new Block{R=r,W=w,H=r.Length,Kind=2,N=at.Length,Dx=at.Select(a=>a.Item1).ToArray(),Dy=at.Select(a=>a.Item2).ToArray(),Pose=at.Select(a=>a.Item3).ToArray()};
            var os=g.Items[0].Orientations;int o=Zero(g.Items[0]);g.Ones=Enumerable.Range(0,g.Gun?os.Count:1).Select(k=>(k+o)%os.Count).Select(k=>Unit(g.Masks[k],os[k].Mask.Width,new[]{(0,0,k)})).ToArray();
            if(g.Gun)for(int a=0;a<os.Count;a++)for(int b=0;b<os.Count;b++)
            {
                var ma=os[a].Mask;var mb=os[b].Mask;if(a==b||ma.Height!=mb.Height||ma.Width>ma.Height||mb.Width>mb.Height||g.Owt!=null)continue;
                int x=1;while(Hit(g.Masks[a],0,0,g.Masks[b],x,0))x++;var r=new ulong[ma.Height];for(int k=0;k<r.Length;k++)r[k]=g.Masks[a][k]|g.Masks[b][k]<<x;
                var u=Unit(r,Math.Max(ma.Width,x+mb.Width),new[]{(0,0,a),(x,0,b)});if(g.Two==null||u.W<g.Two.W){g.Two=u;}
            }
        }
        if(g.Gun&&g.Two==null)return null;int way=Next(4);if(bestAny&&(bestKey[3]>=Mess||bestKey[7]>=hmin+High)&&Next(100)<LooseShare)way+=4;int skip=Next(100)<SkipShare?1+Next(W-1):0;int turn=g.Gun&&(g.N&1)==1&&Next(100)<OddShare?Next(g.Ones.Length):0;if(skip==0&&turn==0&&way<4)return g.Flows[way];
        int code=way+1|skip<<4|turn<<10;if(!g.Ways.TryGetValue(code,out var f))g.Ways[code]=f=new Block{Flow=code,Single=g.Best};return f;
    }
    ulong Nearby(Block b,int y)
    {
        ulong f=0;for(int r=0;r<b.H;r++)for(ulong v=near[y+r],m=b.R[r];m!=0;m&=m-1)f|=v>>Tz(m);return f;
    }
    (int x,int y,int o)[] flow=new (int x,int y,int o)[0];
    Block? Flow(int i,int first,int way)
    {
        var g=groups[i];if(near.Length<PH+2){near=new ulong[PH+2];wet=new ulong[PH+2];}Array.Clear(near,0,PH+2);Array.Clear(wet,0,PH+2);
        int skip=way>>4&63,turn=way>>10,apart=0;way=(way&15)-1;bool loose=way>3;way=way%4+1;ulong keep=~Ones(skip);
        int n=g.N,count=0,top=PH,end=0,from1=first,from2=first;ulong all=0;if(flow.Length<n)flow=new (int x,int y,int o)[n];var s=flow;
        while(count<n)
        {
            var u=g.Gun&&n-count>1?g.Two:g.Ones[turn];int bx=-1,by=0;bool right=count==0?side[i]==1:(way&1)==0,deep=count==0?side[i]==2:way>2;
            bool none=true;ref int low=ref(u==g.Two?ref from2:ref from1);
            for(int y=low;y+u.H<=cap;y++)
            {
                ulong f=Fits(u,y);if(none){if(f==0)continue;low=y;none=false;}if(skip>0&&n-count<=u.N)f&=keep;if(f!=0&&count>0&&!loose)f&=Nearby(u,y);if(f==0)continue;int x=right?63-Lead(f):Tz(f);
                if(!deep){bx=x;by=y;break;}if(bx<0||(right?x>bx:x<bx)){bx=x;by=y;if(x==(right?W-u.W:0))break;}
            }
            if(bx<0)return null;if(loose&&count>0&&(Nearby(u,by)>>bx&1)==0)apart++;
            for(int k=0;k<u.N;k++)s[count++]=(bx+u.Dx[k],by+u.Dy[k],u.Pose[k]);
            for(int r=0;r<u.H;r++){ulong v=u.R[r]<<bx;int y=by+r;occ[y]|=v;wet[y]|=v;all|=v;near[y]|=(v<<1|v>>1)&full;near[y+1]|=v;if(y>0)near[y-1]|=v;}
            top=Math.Min(top,by);end=Math.Max(end,by+u.H);
        }
        int x0=Tz(all),h=end-top,w=64-Lead(all)-x0;for(int r=0;r<h;r++){wet[r]=wet[top+r]>>x0;}
        px[i]=x0;py[i]=top;
        foreach(var q in g.All)if(q.W==w&&q.H==h){bool same=true;for(int r=0;r<h&&same;r++)same=q.R[r]==wet[r];if(same)return pb[i]=q;}
        // rows from top to bottom, left to right; most flows are already in that order
        for(int k=1;k<n;k++){var v=s[k];int j=k-1;while(j>=0&&(s[j].y>v.y||s[j].y==v.y&&s[j].x>v.x)){s[j+1]=s[j];j--;}s[j+1]=v;}
        Sizes(g);
        var b=g.Spare.Count>0?g.Spare.Pop():new Block{Kind=2,Pooled=true,Group=i,Bent=true,N=n,R=NoBox,Box=NoBox,Dx=new int[n],Dy=new int[n],Pose=new int[n],Masks=g.Masks,Wide=g.Wide,Tall=g.Tall};lent.Add(b);
        b.W=w;b.H=h;b.Bad=1+PatchCost*apart+(turn>0?OddCost:0);b.Pose0=s[0].o;b.ItemH=g.Tall[s[0].o];b.Iw=g.Wide[s[0].o];b.Nooks=-1;b.Edge=b.Tail=0;b.Ready=false;b.R=Sized(b.R,h);if(g.Gun){b.Box=Sized(b.Box,h);Array.Clear(b.Box,0,h);}Array.Copy(wet,b.R,h);
        int rows=0,here=0,most=0,run=0,lone=0;for(int k=0;k<n;k++)
        {
            b.Dx[k]=s[k].x-x0;b.Dy[k]=s[k].y-top;b.Pose[k]=s[k].o;if(k==0||s[k].y!=s[k-1].y){rows++;here=0;}here++;
            if(k==n-1||s[k+1].y!=s[k].y){most=Math.Max(most,here);run=here==1?run+1:0;lone=Math.Max(lone,run);}
        }
        b.Rows=rows;b.Fx=Tz(b.R[0]);b.Top=Tz(~(b.R[0]>>b.Fx));
        if(g.Gun){for(int k=0;k<n;k++)for(int r=0;r<g.Tall[s[k].o];r++)b.Box[b.Dy[k]+r]|=Ones(g.Wide[s[k].o])<<b.Dx[k];for(int r=0;r<h;r++)b.Box[r]&=~b.R[r];b.Single=Singles(g,b);}
        else{if(g.Fewest==0)Capacity(g,b.Iw,b.ItemH);if(lone>=2&&most>=2||g.Fewest==1&&rows>=3&&most==1)b.Tail=1;}
        return pb[i]=b;
    }
    int stuck,sound;
    // Poured shapes of a layout that was not kept are used again: asking for memory all the time slows every search down.
    readonly List<Block> lent=new(),held=new();readonly Stack<ulong[]>?[] sized=new Stack<ulong[]>?[PH0+1];const int MostHeld=200;
    ulong[] Sized(ulong[] r,int n)
    {
        if(r.Length==n)return r;if(r!=NoBox)(sized[r.Length]??=new()).Push(r);var s=sized[n];return s!=null&&s.Count>0?s.Pop():new ulong[n];
    }
    // Once many have piled up, those that no layout still in use refers to are free again as well.
    void Sweep()
    {
        foreach(var b in held)b.Held=false;void Mark(Block?[] l){foreach(var b in l)if(b!=null)b.Held=true;}
        Mark(pastB);Mark(pb);Mark(bb0);Mark(sb);Mark(pick);Mark(pickWas);int k=0;
        for(int j=0;j<held.Count;j++){var b=held[j];if(b.Held)held[k++]=b;else{var g=groups[b.Group];(b.Ry==Rows0?g.Drops:g.Spare).Push(b);}}
        held.RemoveRange(k,held.Count-k);
    }
    void Reuse(){foreach(var b in lent)if(!b.Held){var g=groups[b.Group];(b.Ry==Rows0?g.Drops:g.Spare).Push(b);}lent.Clear();}
    void Accept(int e)
    {
        sound=e<Unfit?groups.Length:stuck;for(int q=from;q<sound;q++){(past[q],next[q])=(next[q],past[q]);pastX[q]=nextX[q];var b=pastB[q]=pb[seq[q]]!;if(!b.Held){b.Held=true;if(b.Pooled)held.Add(b);}pastY[q]=nextY[q];pastH[q]=nextH[q];}known=true;stood=e;if(held.Count>=MostHeld+2*groups.Length)Sweep();
    }
    void Suit(int i,int first)
    {
        var g=groups[i];int top=int.MinValue,m=g.All.Length,some=Math.Min(m,16),at=m>some?Next(m):0,step=m>some?1+m/some:1;
        for(int k=0;k<some+4;k++)
        {
            var b=k<some?g.All[(at+k*step)%m]:Odd(g);if(b==null)continue;
            for(int y=first;y+b.H<=cap;y++)
            {
                ulong f=Fits(b,y);if(f==0)continue;int v=Next(20)-(y+b.H)*4-(b.Bad+b.Tail)*10;if(v+200>top&&(v+=Touching(b,Tz(f),y))>top){top=v;pick[i]=b;}break;
            }
        }
    }
    int Weigh(int bad,int most)
    {
        int n=groups.Length,lone=0;if(right.Length<n){right=new int[n];bottom=new int[n];byTop=new int[n];}int h=0;for(int i=0;i<n;i++){var b=pb[i]!;right[i]=px[i]+b.W;h=Math.Max(h,bottom[i]=py[i]+b.H);lone+=b.Single;}lone=(lone-bestKey[0])*400;
        int o=Outline(most==int.MaxValue?most:most-LineCost*bad-lone)+LineCost*bad+lone;if(o>most)return o;
        // every part only adds, so a layout that is already too dear need not be read to the end
        int far=most>int.MaxValue-100?int.MaxValue:most+60;o+=Styles(h);if(o>far)return o;seams=Seams(h);o+=seams;if(o>far){seams=int.MinValue;return o;}
        Tidy(bad);o+=LineCost*(key[4]-bad)+JoinCost*key[5];if(o>far){seams=int.MinValue;return o;}
        zones=zoneCost==0?0:zoneCost*Strays();o+=zones;if(o>far){seams=zones=int.MinValue;return o;}
        seams=zones=int.MinValue;int fine=Alone();o+=FineCost*fine;if(o>far)return o;int gaps=Gaps();fine+=gaps;o+=FineCost*gaps;if(o>far)return o;int over=Inverted();fine+=over;o+=FineCost*over;
        key[6]=fine;key[10]=0;key[11]=beside;int e=key[12]=o-lone;if(o>most)return o;
        if(e<=bestKey[12]&&lone<=0){Space();key[10]=-Near();if(Cmp(key,bestKey)<0){Array.Copy(key,levelKey,Keys);levelAny=true;if(sx.Length<n){sx=new int[n];sy=new int[n];sb=new Block[n];}Array.Copy(px,sx,n);Array.Copy(py,sy,n);Array.Copy(pb,sb,n);for(int i=0;i<n;i++)sb[i].Held=true;Keep();}}
        return e+lone;
    }
    // Shapes that are not one plain grid: two widths under each other, or odd outlines packed as closely as they go.
    ulong[] room=new ulong[0];
    Block? Odd(Group g)
    {
        if(g.Gun||g.N<3)return null;int o=Zero(g.Items[0]);var m=g.Items[0].Orientations[o].Mask;int w=m.Width,h=m.Height,wide=Math.Min(W/w,g.N-1),n=g.N;bool rect=m.Area==w*h;int code;
        if(rect)
        {
            if(wide<2)return null;
            if(!steps.TryGetValue(g.Id,out var list))
            {
                // both parts are full rows, or the lower one ends in a single short row
                var l=new List<int>();for(int a0=1;a0<=wide;a0++)for(int r0=1;a0*r0<n&&r0*h<PH;r0++)for(int b0=1;b0<=wide;b0++)if(a0!=b0&&((n-a0*r0)%b0==0||a0>b0&&b0>1&&n-a0*r0>b0)&&(r0+(n-a0*r0+b0-1)/b0)*h<=PH){int z=a0<<14|b0<<8|r0<<1;l.Add(z);if((n-a0*r0)%b0==0){l.Add(z);l.Add(z|1);}}
                steps[g.Id]=list=l.ToArray();
            }
            if(list.Length==0)return null;int pickd=list[Next(list.Length)],a=pickd>>14,b=pickd>>8&63,r=pickd>>1&127;bool side=(pickd&1)==1;
            int off=Next(100)<OffShare?1+Next(Math.Min(30,Math.Max(a,b)*w)):0;code=off<<26|g.Id<<20|pickd;if(bentShapes.TryGetValue(code,out var known))return known;// now and then the lower part stands a few cells to one side
            int rows=r+(n-a*r+b-1)/b,right=side?Math.Max(a,b):0;if(rows*h>PH){bentShapes[code]=null;return null;}var s=new (int x,int y,int o)[n];
            for(int i=0;i<n;i++){int j=i-a*r;s[i]=off>0?j<0?(i%a*w+(side?off:0),i/a*h,o):(j%b*w+(side?0:off),(r+j/b)*h,o):j<0?((i%a+(side?right-a:0))*w,i/a*h,o):((j%b+(side?right-b:0))*w,(r+j/b)*h,o);}
            if(off>0){int wide1=0;foreach(var z in s)wide1=Math.Max(wide1,z.x+w);if(wide1>W){bentShapes[code]=null;return null;}}
            return bentShapes[code]=Bend(g,s,rows);
        }
        if(g.Weave==null)Weaves(g,o,w,h);
        if(g.Weave!.Length>0&&Next(100)<WeaveShare)
        {
            // a repeating pattern cut to some width: the first n places, row by row
            int which=Next(g.Weave.Length);var (dx,shift,pitch)=g.Weave[which];bool tall=Next(100)<ColShare;int cut=tall?h+Next(Math.Max(1,Math.Min(PH,n*h)-h+1)):w+Next(Math.Max(1,W-w+1)),phase=Next(dx);long deal=(long)g.Id<<32|1L<<31|(tall?1L<<30:0)|(long)which<<20|(long)cut<<10|(long)phase;if(bentShapes.TryGetValue(deal,out var woven))return woven;
            if(tall)
            {
                // the same, but cut to some height: the first n places, column by column
                var col=new List<(int x,int y,int o)>();for(int l=0;l*pitch+h<=cut;l++)for(int x=(phase+l*shift)%dx;x+w<=W;x+=dx)col.Add((x,l*pitch,o));
                if(col.Count<n){bentShapes[deal]=null;return null;}
                col.Sort((a,b)=>a.x!=b.x?a.x.CompareTo(b.x):a.y.CompareTo(b.y));col.RemoveRange(n,col.Count-n);col.Sort((a,b)=>a.y!=b.y?a.y.CompareTo(b.y):a.x.CompareTo(b.x));
                int up=col[0].y,ranks=1;for(int i=0;i<n;i++){if(i>0&&col[i].y!=col[i-1].y)ranks++;}for(int i=0;i<n;i++)col[i]=(col[i].x,col[i].y-up,o);return bentShapes[deal]=Bend(g,col.ToArray(),ranks);
            }
            var q=new (int x,int y,int o)[n];int got=0,line=0,lines1=0;for(;got<n&&line*pitch+h<=PH;line++){int was=got;for(int x=(phase+line*shift)%dx;x+w<=cut&&got<n;x+=dx)q[got++]=(x,line*pitch,o);if(got>was)lines1++;else if(line>dx)break;}
            if(got==n&&q[0].y>0){int up=q[0].y;for(int i=0;i<n;i++)q[i].y-=up;}return bentShapes[deal]=got<n?null:Bend(g,q,lines1);
        }
        int width=w+Next(Math.Max(1,W-w+1));code=g.Id<<20|width;bool wild=n<=20&&Next(2)==0;if(!wild&&bentShapes.TryGetValue(code,out var old))return old;
        var c=new (int x,int y,int o)[n];if(room.Length<=PH)room=new ulong[PH+1];var at=room;var mask=g.Masks[o];ulong lim=~Ones(width);int done=0;for(int y=0;y<=PH;y++)at[y]=lim;
        for(;done<n;done++){bool put=false;for(int y=0;y+h<=PH&&!put;y++)for(int x=0;x+w<=width&&!put;x++){bool hit=false;for(int k=0;k<h&&!hit;k++)hit=(at[y+k]&(mask[k]<<x))!=0;if(hit||wild&&Next(8)==0)continue;for(int k=0;k<h;k++)at[y+k]|=mask[k]<<x;c[done]=(x,y,o);put=true;}if(!put)break;}
        if(done<n){if(!wild)bentShapes[code]=null;return null;}
        Array.Sort(c,(a,b)=>a.y!=b.y?a.y.CompareTo(b.y):a.x.CompareTo(b.x));int lines=1;for(int i=1;i<n;i++)if(c[i].y!=c[i-1].y)lines++;var made=Bend(g,c,lines);if(!wild)bentShapes[code]=made;return made;
    }
    // How an odd outline repeats with the least waste: every dx to the right, each next row lower by pitch and moved by shift.
    void Weaves(Group g,int o,int w,int h)
    {
        var all=new List<(int dx,int shift,int pitch)>();var m=g.Masks[o];int least=int.MaxValue;
        for(int pass=0;pass<2;pass++)for(int dx=1;dx<=Math.Max(2*w,m.Sum(Pop)*WeaveSlack/100);dx++)
        {
            if(Hit(m,0,0,m,dx,0)||2*dx<2*w&&Hit(m,0,0,m,2*dx,0))continue;
            for(int pitch=1;pitch<=h;pitch++)for(int shift=0;shift<dx;shift++)
            {
                if(pass==0?dx*pitch>=least:dx*pitch*100>least*WeaveSlack)continue;bool ok=true;
                for(int r=1;r*pitch<h&&ok;r++)for(int x=(r*shift)%dx-((w+dx-1)/dx+1)*dx;x<w&&ok;x+=dx)ok=!(x>=0?Hit(m,0,0,m,x,r*pitch):Hit(m,-x,0,m,0,r*pitch));
                if(!ok)continue;if(pass==0)least=dx*pitch;else if(all.Count<200)all.Add((dx,shift,pitch));
            }
        }
        g.Weave=all.ToArray();
    }
    const int OffShare=30,WeaveShare=50,WeaveSlack=120,ColShare=40;
    static void Sizes(Group g){if(g.Wide==null){var os=g.Items[0].Orientations;g.Wide=new int[os.Count];g.Tall=new int[os.Count];for(int k=0;k<os.Count;k++){g.Wide[k]=os[k].Mask.Width;g.Tall[k]=os[k].Mask.Height;}}}
    readonly List<Block> bends=new();
    Block? Bend(Group g,(int x,int y,int o)[] s,int rows){var made=bends;made.Clear();Listed(g,made,s,rows,true);if(made.Count==0)return null;var b=made[0];b.Group=g.Id;b.Bent=true;b.Bad=Math.Max(1,b.Bad);b.Ex=false;return b;}
    int[] caps=new int[0];int area,hmin;CancellationToken token;
    void Keep(){if(bestAny&&Cmp(levelKey,bestKey)>=0)return;Array.Copy(levelKey,bestKey,Keys);bestAny=true;int n=groups.Length;bx0=new int[n];by0=new int[n];bb0=new Block[n];Array.Copy(sx,bx0,n);Array.Copy(sy,by0,n);Array.Copy(sb,bb0,n);bestGroups=groups;}
    /// <summary>Runs several independent searches at once and keeps the tidiest result, the first one on a tie. The number of
    /// searches is fixed, so the layout never depends on the machine; fewer cores only take longer.</summary>
    // The copies meet after every round and stop together once the best has stood still for long enough, and longer still while
    // only one start has reached it. No round starts before all have ended the last: the outcome does not depend on timing. The
    // two kinds of search are scored differently, so each has its own best.
    const int Round=1500,Slow=5000,Wide=300,Some=6,SomeShare=20,MostTries=40000,CellTries=8000000,Calm=1000,MostWait=4,Taller=16,TallerBy=1600,Need=2,Many=10,More=6,MoreBy=500,PolishTries=2000,PolishTurn=1000;
    // Only the crew's lock guards this; a round is closed when every copy has told its part.
    sealed class Meeting
    {
        int turnWait,calm,extra;bool first=true,any;readonly int[] low={int.MaxValue,int.MaxValue},lows={int.MaxValue,int.MaxValue},hits=new int[2],tell=new int[2];readonly List<(int kind,int round)> told=new();
        public readonly int[] Best=new int[2];readonly int effort;public bool Stop,Answer;public Meeting(int effort){this.effort=effort;}
        /// <param name="cost">The best this copy has.</param><param name="round">What the start that just ended came to, told once.</param>
        public void Tell(int cost,int round,int kind,int patience,int more)
        {
            lock(told){lows[kind]=Math.Min(lows[kind],cost);told.Add((kind,round));turnWait=first?patience:Math.Max(turnWait,patience);extra=first?more:Math.Max(extra,more);first=false;}
        }
        bool Agreed(int kind){int k=effort>1?2:1;return hits[kind]>=Many*k||hits[kind]>=Some*k&&hits[kind]*100>=tell[kind]*SomeShare;}
        bool Sure(int kind)=>low[kind]==int.MaxValue||hits[kind]>=Need;
        public void Close()
        {
            // counted only now, when all have spoken: who came first must not matter
            for(int k=0;k<2;k++)if(lows[k]<low[k]){low[k]=lows[k];hits[k]=0;any=true;}foreach(var (kind,round) in told){if(round==int.MaxValue)continue;tell[kind]++;if(round==low[kind])hits[kind]++;}told.Clear();
            if(any)calm=0;else if(++calm>=(turnWait+(Sure(0)&&Sure(1)?0:extra))*effort||Agreed(0)&&Agreed(1))Stop=true;any=false;Best[0]=low[0];Best[1]=low[1];Answer=Stop;first=true;
        }
    }
    Meeting? meet;
    /// <summary>Lets other threads help with one <see cref="Best"/>. The caller alone gets it done; each helper only makes it
    /// quicker, may come at any time, and never changes the layout. This class starts no threads.</summary>
    public sealed class Crew
    {
        readonly object gate=new();Action<int>? step;readonly List<int> open=new();int busy;bool closed,done;Action? turn;
        /// <summary>How many helpers are worth asking for: one core stays free for the game.</summary>
        public static int Wanted=>Math.Max(0,Math.Min(8,Environment.ProcessorCount-1)-1);
        /// <summary>Works until the job is done. Goes away by itself when no job turns up.</summary>
        public void Help(CancellationToken cancel=default){int idle=0;Work(()=>closed||cancel.IsCancellationRequested||step==null&&++idle>100);}
        /// <summary>Sends the helpers away, also those still to come; a job under way is then finished by its caller alone.
        /// Call it on every path, also when no job was started.</summary>
        public void Close(){lock(gate){closed=true;Monitor.PulseAll(gate);}}
        internal void Run(int copies,Action<int> step,Action turn){lock(gate){if(this.step!=null)throw new InvalidOperationException("A crew works once.");this.turn=turn;for(int i=copies-1;i>=0;i--)open.Add(i);this.step=step;Monitor.PulseAll(gate);}Work(null);}
        internal void Again(int copy){lock(gate)next.Add(copy);}
        readonly List<int> next=new();
        // the caller stays until every copy has ended, so nobody is left at work behind its back
        void Work(Func<bool>? leave)
        {
            for(;;)
            {
                int i;
                lock(gate)
                {
                    while(open.Count==0||step==null){if(done||leave!=null&&leave())return;Monitor.Wait(gate,20);}
                    if(leave!=null&&leave())return;i=open[open.Count-1];open.RemoveAt(open.Count-1);busy++;
                }
                step!(i);
                lock(gate)
                {
                    if(--busy>0||open.Count>0)continue;
                    if(next.Count==0){done=true;Monitor.PulseAll(gate);return;}
                    turn!();next.Sort();for(int k=next.Count-1;k>=0;k--)open.Add(next[k]);next.Clear();Monitor.PulseAll(gate);
                }
            }
        }
    }
    /// <param name="longer">Up to four times the time; about one box in twenty then looks better.</param>
    /// <param name="crew">Helpers on other threads, if there are any.</param>
    public static FastPack Best(LayoutProblem problem,int copies=8,CancellationToken cancel=default,bool longer=false,Crew? crew=null)
    {
        var all=new FastPack[copies];var failed=new Exception?[copies];var at=new IEnumerator<bool>?[copies];var meet=copies>1?new Meeting(longer?4:1):null;crew??=new Crew();
        // one round of one copy
        void Step(int i)
        {
            try
            {
                if(at[i]==null){all[i]=new FastPack(problem){copy=i,meet=meet,effort=longer?4:1};at[i]=all[i].Steps(cancel:cancel).GetEnumerator();}
                if(at[i]!.MoveNext()){crew.Again(i);return;}
                if(all[i].flat&&meet!=null)lock(crew)meet.Stop=true;
            }
            catch(Exception e){failed[i]=e;}
        }
        crew.Run(copies,Step,()=>meet?.Close());
        cancel.ThrowIfCancellationRequested();foreach(var e in failed)if(e!=null)throw new InvalidOperationException("search failed",e);
        var best=all[0];for(int i=1;i<copies;i++)if(all[i].Result!=null&&(best.Result==null||best.Cmp(all[i].bestKey,best.bestKey)<0))best=all[i];return best;
    }
    /// <summary>One search on its own.</summary>
    public Placement[]? Solve(long unit=100,long findSteps=60000,long lowerSteps=24000,long improveSteps=10000,int perRun=30,int work=500000,CancellationToken cancel=default)
    {foreach(var _ in Steps(unit,findSteps,lowerSteps,improveSteps,perRun,work,cancel)){}return Result;}
    public Placement[]? Result;int copy,effort=1;
    /// <summary>Null when no legal layout was found within the step budget; the caller then keeps its current engine.</summary>
    IEnumerable<bool> Steps(long unit=100,long findSteps=60000,long lowerSteps=24000,long improveSteps=10000,int perRun=30,int work=500000,CancellationToken cancel=default)
    {
        token=cancel;if(Shapely){zoneCost=0;seamCost=cutCost=6;nookCost=3;}
        area=0;foreach(var i in p.Items)area+=i.Area;caps=new int[PH+1];hmin=0;for(int y=0;y<PH;y++)caps[y+1]=caps[y]+W-Pop(blocked[y]);
        while(hmin<PH&&caps[hmin]<area)hmin++;Info.Hmin=hmin;foreach(var f in p.Fixed)Info.Hmin=Math.Max(Info.Hmin,f.Y+f.Mask.Height);
        var plans=new List<(Group[] G,bool Locked,int Single)>();
        if(gunKinds.Count==0)plans.Add((new Group[0],true,0));
        else
        {
            var seen=new HashSet<string>();
            for(int v=0;v<4;v++)
            {
                var made=Plan(v);var guns=new Group[made.Count];string sig="";int single=0;bool ok=true;
                var names=new List<string>();for(int i=0;i<guns.Length;i++){guns[i]=Gun(made[i]);single+=guns[i].Best;if(guns[i].All.Length==0)ok=false;string q="";foreach(var k in made[i])q+=k.Name+"+";names.Add(q);}
                names.Sort(string.CompareOrdinal);sig=string.Join(";",names);if(ok&&seen.Add(sig))plans.Add((guns,true,single));
            }
            // most gun pairs first; pairs are given up only when nothing fits
            var order=new List<(Group[] G,bool Locked,int Single)>();foreach(var a in plans){int i=order.Count;while(i>0&&order[i-1].Single>a.Single)i--;order.Insert(i,a);}
            foreach(var a in plans)order.Add((a.G,false,a.Single+100));plans=order;
        }
        if(plans.Count==0){Info.Why="none";yield break;}// so many guns that no grouping of them fits the box
        int[] budgets={0,1,3,8,20,999};int round=0;int own=copy*13,t=own,bestPlan=-1,bestE=0;long spent=0;want=perRun;
        // 1. any layout: short tries, growing, lowest height first
        for(int go=0;go<2&&!bestAny;go++)
        {
            if(go==1){if(gunKinds.Count==0)break;lean=true;spent=0;round=0;}
            for(long step=unit;!bestAny&&spent<findSteps;step*=2,round++)
                for(int i=0;i<plans.Count&&!bestAny;i++)
                {
                    Use(plans[i].G,plans[i].Locked);
                    for(HL=hmin;HL<=PH&&!bestAny;HL++)for(int q=0;q<Math.Min(6,3+round);q++)
                    {
                        int e=budgets[q];if(q>0&&caps[HL]-area<=budgets[q-1])break;levelAny=false;
                        for(int k=0;k<2+2*round&&!levelAny&&spent<findSteps;k++){bound=99;long b=Info.Nodes;bool all=Run(t++,e,caps[HL]-area,Math.Min(step,findSteps-spent));spent+=Info.Nodes-b+20;if(all)break;}
                        if(levelAny){Keep();bestPlan=i;bestE=e;break;}
                        if(spent>=findSteps)break;
                        if(q==2||caps[HL]-area<=e)for(int k=0;k<3+3*round&&!levelAny;k++){long b=Info.Nodes;Corner(own+round*9+k,0,round>1);spent+=Info.Nodes-b;if(levelAny){Keep();bestPlan=i;bestE=Math.Min(20,bestKey[3]);}}
                        if(bestAny)break;
                    }
                }
            // last resort: the whole box, and kinds may bend around corners
            HL=PH;for(int i=0;i<plans.Count&&!bestAny;i++){Use(plans[i].G,plans[i].Locked);for(int k=0;k<12&&!bestAny;k++){levelAny=false;Corner(k,0,true);if(levelAny){Keep();bestPlan=i;bestE=Math.Min(20,bestKey[3]);}}}
        }
        seed=2463534242u+(uint)copy*77747u;for(int i=0;i<plans.Count&&!bestAny;i++){Use(plans[i].G,plans[i].Locked);foreach(var _ in Anneal(work/plans.Count))yield return true;if(bestAny){bestPlan=i;bestE=Math.Min(20,bestKey[3]);}}eye=false;
        if(!bestAny){Info.Why="none";yield break;}
        // 2. lower, fewer single guns, fewer holes
        spent=0;int turnC=own;bool settled=false;
        for(long step=unit*2;spent<lowerSteps&&!settled;step*=2)
        {
            settled=true;
            for(int i=0;i<=bestPlan&&spent<lowerSteps;i++)
            {
                if(plans[i].Single>=bestKey[0]+100)break;bool fewer=plans[i].Single<bestKey[0]&&i<bestPlan;int top=fewer?PH:bestKey[7];if(!fewer&&(top<=hmin||bestKey[1]<=Info.Hmin)&&bestKey[3]==0)continue;
                Use(plans[i].G,plans[i].Locked);
                for(HL=hmin;HL<=top&&spent<lowerSteps;HL++)
                {
                    bool same=HL==bestKey[7]&&!fewer;foreach(int e in budgets)
                    {
                        if(e>0&&caps[HL]-area<1||e>20)break;if(same&&e>=bestKey[3])break;
                        levelAny=false;bound=99;long b=Info.Nodes;bool all=Run(t++,e,caps[HL]-area,Math.Min(step,lowerSteps-spent));spent+=Info.Nodes-b+20;if(!all)settled=false;
                        if(levelAny&&Cmp(levelKey,bestKey)<0){Keep();bestPlan=i;bestE=e;goto next;}
                        if(spent>=lowerSteps)break;
                    }
                    for(int k=0;k<3&&spent<lowerSteps;k++){levelAny=false;long b=Info.Nodes;Corner(turnC++,0,Bent()&&step>unit*4);spent+=Info.Nodes-b;if(levelAny&&Cmp(levelKey,bestKey)<0){Keep();bestPlan=i;bestE=Math.Min(20,bestKey[3]);goto next;}}
                }
            }
            continue;next:settled=false;
        }
        // 3. tidier at the same height
        lowest=Math.Max(hmin,bestKey[7]);eye=true;spent=0;seed=2463534242u+(uint)copy*77747u;int turn=0;var ties=new List<int>();for(int i=0;i<plans.Count;i++)if(i==bestPlan||plans[i].Locked&&plans[i].Single==plans[bestPlan].Single&&plans[bestPlan].Locked)ties.Add(i);
        int using_=-1,whole=0;
        while(spent<improveSteps&&!Perfect(bestKey))
        {
            HL=Math.Min(PH,lowest+((turn/ties.Count)%3==2?1:0));int i=ties[turn%ties.Count];if(using_!=i){Use(plans[i].G,plans[i].Locked);using_=i;}
            Array.Copy(bestKey,levelKey,Keys);levelAny=true;int now=bestKey[4],aim=turn/ties.Count&3;bound=aim==0?Math.Max(1,(now+1)/2):now+(aim==1?1:aim==2?2:4);loose=aim>=2;
            long b=Info.Nodes;int go=turn/ties.Count+own;want=300;long step=Math.Min(aim==3?unit*4:unit*2,improveSteps-spent);
            if((go&1)==1&&i==bestPlan&&groups.Length>3&&!Bent())Rest(go*5+go/4&31,1+(go>>1)*3%7,Math.Max(bestE,3),caps[HL]-area,step);
            else if(Run(go*5+go/4&31,bestE,caps[HL]-area,step)&&aim==2&&found<want){if(HL>lowest||HL==PH)whole|=2;else whole|=1;if(whole==3||whole==2&&ties.Count==1)turn=999;}
            spent+=Info.Nodes-b+20;if(Cmp(levelKey,bestKey)<0){Keep();bestPlan=i;}if(++turn>4000)break;
        }
        if(using_!=bestPlan)Use(plans[bestPlan].G,plans[bestPlan].Locked);foreach(var _ in Anneal(work*effort))yield return true;Gather();
        Info.Height=bestKey[1];Info.Enclosed=bestKey[3];Result=Output();
    }
}
