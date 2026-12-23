using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.IO;
using Microsoft.Win32;
using System.Reflection;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Collections.Generic;
// Rendered frames belong to one GIF and one crop/size/filter configuration.
sealed class FrameCache : IDisposable {
 readonly Dictionary<int,Bitmap> frames=new Dictionary<int,Bitmap>();
 readonly Queue<int> order=new Queue<int>();
 public Bitmap Get(Image gif,int frame,Rectangle crop,int width,int height,bool flip,bool preview){
  Bitmap b;
  bool hit=frames.TryGetValue(frame,out b);
  if(!hit||preview)gif.SelectActiveFrame(FrameDimension.Time,frame);
  if(hit)return b;
  int limit=Math.Min(512,48*1024*1024/(width*height*4));
  while(order.Count>=Math.Max(1,limit)){
   int oldest=order.Dequeue();frames[oldest].Dispose();frames.Remove(oldest);
  }
  b=new Bitmap(width,height);
  using(Graphics g=Graphics.FromImage(b)){
   g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
   g.DrawImage(gif,new Rectangle(Point.Empty,b.Size),crop,GraphicsUnit.Pixel);
  }
  if(flip)b.RotateFlip(RotateFlipType.RotateNoneFlipX);
  frames.Add(frame,b);order.Enqueue(frame);return b;
 }
 public void Dispose(){foreach(Bitmap b in frames.Values)b.Dispose();frames.Clear();order.Clear();}
}
class Walk{
 public double x,y,u,v;
 public int edge,mode;
 public double angle,turn,entry;const double HALF=Math.PI/2;
 public Rectangle r;
 public int w,h;
 public static double C(double a,double b,double c){return Math.Max(b,Math.Min(c,a));}
 public void Move(double dt,int speed){
  double q=Math.Min(1.55*Math.Max(w,h),Math.Min(r.Width,r.Height)*.49);
  double radius=Math.Sqrt(q*q-w*w*.25)-h*.5;
  double pad=q-radius;
  double a=(edge%2==0?w:h)/2.0,b=(edge%2==0?h:w)/2.0,l=r.Left+a,t=r.Top+b,R=r.Right-a,B=r.Bottom-pad;
  l=Math.Max(l,r.Left+pad+1);
  if(mode!=0){x=C(x,l,R);y=C(y,t,B);turn=angle=0;}
  if(mode==1)return;
  if(mode==2){
   while(dt>0){
    double z=Math.Min(dt,.004);dt-=z;v+=1900*z;x+=u*z;y+=v*z;
    if(x<l||x>R)u*=-.56;if(y<t)v=Math.Abs(v)*.5;
    if(y>=B){v*=-.50;u*=.61;if(Math.Abs(v)<110){mode=0;v=u=0;y=B;break;}}
    x=C(x,l,R);y=C(y,t,B);
   }
   return;
  }
  double X=x,Y=y,left=r.Left,right=r.Right,top=r.Top,bottom=r.Bottom;
  double d=dt*speed;
  for(int it=0;it<12;it++){
   double ar=radius;
   if(edge==0){
    if(turn==0)entry=Math.Min(radius,Math.Max(1.0,X-left-pad));
    ar=Math.Min(radius,Math.Max(1.0,entry));
   }
   double cx=(edge<2?left+pad+ar:right-pad-ar);
   double cy=(edge==0||edge==3?bottom-pad-ar:top+pad+ar);
   double heading=edge*HALF;
   if(turn==0){
    double gap=edge==0?X-cx:edge==1?Y-cy:edge==2?cx-X:cy-Y;
    double rem=Math.Max(0.0,gap-d);
    X=cx-ar*Math.Sin(heading)+rem*Math.Cos(heading);
    Y=cy+ar*Math.Cos(heading)+rem*Math.Sin(heading);
    if(rem>0)break;
    d-=Math.Max(0.0,gap);
   }
   double len=(HALF-turn)*ar;
   turn=Math.Min(HALF,turn+d/ar);
   X=cx-ar*Math.Sin(heading+turn);
   Y=cy+ar*Math.Cos(heading+turn);
   if(d<len)break;
   d-=len;edge=(edge+1)%4;turn=0;
  }
  angle=edge*HALF+turn;
  x=X;y=Y;
 }
}
class Moru:Form{
 [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 static System.Threading.Mutex mutex;
 [STAThread]static void Main(){
  bool ok;mutex=new System.Threading.Mutex(true,"Local\\NiizaMoruWalk",out ok);
  if(!ok){MessageBox.Show("すでにおさんぽ中です。通知領域のもるちゃんを開いてください。");return;}
  if(Environment.OSVersion.Platform==PlatformID.Win32NT)SetProcessDPIAware();
  Application.EnableVisualStyles();
  try{Application.Run(new Moru());}catch(Exception e){MessageBox.Show(e.Message,"MoruWalk");}
  GC.KeepAlive(mutex);
 }
 protected override bool ShowWithoutActivation{get{return true;}}
 Walk m=new Walk();
 NotifyIcon tray=new NotifyIcon();
 Form gui=new Form();
 PictureBox preview=new PictureBox();
 Timer timer=new Timer();
 Stopwatch sw=Stopwatch.StartNew();
 double last,stamp,nx,ny,elapsed;
 int[] s={90,118,0,1,0,0,0,0,100,100,0,0,100,100};
 string path="",cfg=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Niiza","MoruWalk.ini");
 const string RK=@"Software\Microsoft\Windows\CurrentVersion\Run";
 Image gif;MemoryStream mem;
 int frame,count;int[] times;
 Bitmap sprite,clockImage;
 string minute;
 readonly FrameCache cache=new FrameCache();
 readonly Label meter=new Label();
 readonly Queue<Tuple<double,double>> samples=new Queue<Tuple<double,double>>();
 double sampled=-1;
 void Sample(double now){
  if(now-sampled<1)return;
  sampled=now;
  using(Process proc=Process.GetCurrentProcess()){
   double cpu=proc.TotalProcessorTime.TotalSeconds;
   samples.Enqueue(Tuple.Create(now,cpu));
   while(samples.Count>1&&now-samples.Peek().Item1>61)samples.Dequeue();
   var first=samples.Peek();double span=now-first.Item1;
   if(span>0)meter.Text=String.Format("CPU {0:F1}%  /  {1:F0}秒平均",100*(cpu-first.Item2)/span,span);
  }
 }
 void Clock(){
  string value=DateTime.Now.ToString("HH:mm");
  if(value==minute)return;
  minute=value;
  if(clockImage==null)clockImage=new Bitmap(63,33);
  using(Graphics g=Graphics.FromImage(clockImage))
  using(Font f=new Font("Segoe UI",12,FontStyle.Bold)){
   g.Clear(Color.LemonChiffon);g.DrawRectangle(Pens.SaddleBrown,0,0,62,32);
   TextRenderer.DrawText(g,value,f,new Rectangle(0,0,62,32),Color.SaddleBrown,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
  }
 }
 Point offset,anchor;bool selecting;
 Rectangle crop;

 NumericUpDown[] nums=new NumericUpDown[4];
 void Save(){
  try{Directory.CreateDirectory(Path.GetDirectoryName(cfg));File.WriteAllLines(cfg,new[]{path,string.Join(",",s)});}catch{}
 }
 bool LoadGif(string p){
  try{
   MemoryStream b=new MemoryStream();
   using(Stream f=p==""?Assembly.GetExecutingAssembly().GetManifestResourceStream("Moru.gif"):File.OpenRead(p)){
    if(f.Length>33554432)throw new Exception(); f.CopyTo(b);
   }
   b.Position=0;Image g=Image.FromStream(b);
   if(g.RawFormat.Guid!=ImageFormat.Gif.Guid)throw new Exception();
   int n=g.GetFrameCount(FrameDimension.Time);
   if((long)n*g.Width*g.Height>64000000)throw new Exception();
   int[] delays=new int[n];byte[] data=null;
   try{data=g.GetPropertyItem(0x5100).Value;}catch{}
   for(int i=0;i<n;i++)delays[i]=data!=null&&data.Length>=4*i+4?Math.Max(20,BitConverter.ToInt32(data,i*4)*10):80;
   if(gif!=null){gif.Dispose();mem.Dispose();}
   gif=g;mem=b;count=n;times=delays;frame=0;path=p;return true;
  }catch{return false;}
 }
 void ResetCrop(){s[10]=s[11]=0;s[12]=s[13]=100;}
 void RefreshPet(){
  Rectangle r=Screen.AllScreens[Math.Min(s[5],Screen.AllScreens.Length-1)].Bounds;
  m.r=new Rectangle(r.X+r.Width*s[6]/100,r.Y+r.Height*s[7]/100,r.Width*s[8]/100,r.Height*s[9]/100);
  crop=new Rectangle(gif.Width*s[10]/100,gif.Height*s[11]/100,Math.Max(1,gif.Width*s[12]/100),Math.Max(1,gif.Height*s[13]/100));
  double k=(double)Math.Min(s[1],Math.Floor(Math.Min(m.r.Width,m.r.Height)*.65))/Math.Max(crop.Width,crop.Height);
  m.w=Math.Max(1,(int)(crop.Width*k));m.h=Math.Max(1,(int)(crop.Height*k));
  cache.Dispose();Render();Save();
 }
 void Render(){
  int k=1+s[2];
  sprite=cache.Get(gif,frame,crop,Math.Max(1,m.w/k),Math.Max(1,m.h/k),s[4]==1,gui.Visible);
  if(gui.Visible)preview.Invalidate();
 }
 void Draw(Graphics g,float x,float y,float edge,float scale){
  var state=g.Save();g.TranslateTransform(x,y);g.RotateTransform(90*edge);
  g.ScaleTransform(scale,scale);g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
  g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
  g.DrawImage(sprite,new Rectangle(-m.w/2,-m.h/2,m.w,m.h));g.Restore(state);
 }
 void Tick(object o,EventArgs e){
  double now=sw.Elapsed.TotalSeconds,dt=Math.Min(.075,now-last);last=now;
  Sample(now);
  if(count>1){
   elapsed+=dt*1000;
   int prev=frame;
   while(elapsed>=times[frame]){elapsed-=times[frame];frame=(frame+1)%count;}
   if(prev!=frame)Render();
  }
  for(double left=dt;left>0;left-=.016)m.Move(Math.Min(.016,left),s[0]);
  int radius=(int)Math.Ceiling(Math.Sqrt(m.w*m.w+m.h*m.h)/2);
  int reach=s[3]==1?Math.Max(radius,(int)(m.w*.44+118)):radius;
  if(s[3]==1){
   Clock();
   double d=m.w*.44+76,f=1-Math.Exp(-11*dt);
   nx+=(Walk.C(m.x+d*Math.Cos(m.angle),m.r.Left+34,m.r.Right-34)-nx)*f;
   ny+=(Walk.C(m.y+d*Math.Sin(m.angle),m.r.Top+20,m.r.Bottom-20)-ny)*f;
   nx=Walk.C(nx,m.x-reach+34,m.x+reach-34);
   ny=Walk.C(ny,m.y-reach+22,m.y+reach-22);
  }else{nx=m.x;ny=m.y;}
  const int slack=72;
  int side=2*(reach+slack+2);
  bool moved=Width!=side||Math.Abs(m.x-Left-side/2)>slack||Math.Abs(m.y-Top-side/2)>slack;
  if(moved)SetBounds((int)Math.Round(m.x)-side/2,(int)Math.Round(m.y)-side/2,side,side);
  int x=(int)Math.Round(m.x)-Left,y=(int)Math.Round(m.y)-Top;
  Rectangle dirty=new Rectangle(x-radius-2,y-radius-2,2*radius+4,2*radius+4);
  if(s[3]==1)dirty=Rectangle.Union(dirty,new Rectangle((int)nx-Left-34,(int)ny-Top-21,69,51));
  if(moved)Invalidate();else Invalidate(Rectangle.Union(previous,dirty));
  previous=dirty;
 }
 Rectangle previous;
 protected override void OnPaint(PaintEventArgs e){
  if(sprite==null)return;
  Graphics g=e.Graphics;int x=(int)Math.Round(m.x)-Left,y=(int)Math.Round(m.y)-Top;
  if(s[3]==1&&clockImage!=null){
   int a=(int)nx-Left,b=(int)ny-Top;
   using(Pen pen=new Pen(Color.SaddleBrown,2))g.DrawBezier(pen,x,y,x,y,a,b+26,a,b);
   g.DrawImageUnscaled(clockImage,a-31,b-16);
   g.FillRectangle(Brushes.BurlyWood,a-10,b-18,20,5);
  }
  Draw(g,x,y,(float)(m.angle*2/Math.PI),1);
 }
 protected override void OnMouseDown(MouseEventArgs e){
  if(e.Button!=MouseButtons.Left)return;
  Capture=true;m.mode=1;m.edge=0;m.turn=m.angle=0;m.u=m.v=0;stamp=sw.Elapsed.TotalSeconds;
  offset=new Point(Cursor.Position.X-(int)m.x,Cursor.Position.Y-(int)m.y);
 }
 protected override void OnMouseMove(MouseEventArgs e){
  if(m.mode!=1)return;
  double x=Cursor.Position.X-offset.X,y=Cursor.Position.Y-offset.Y,now=sw.Elapsed.TotalSeconds,dt=Math.Max(.006,now-stamp);
  if(x==m.x&&y==m.y)return;
  m.u=Walk.C(.5*m.u+.5*(x-m.x)/dt,-2000,2000);m.v=Walk.C(.5*m.v+.5*(y-m.y)/dt,-1800,1800);
  m.x=x;m.y=y;stamp=now;
 }
 protected override void OnMouseUp(MouseEventArgs e){
  if(m.mode!=1)return;
  if(sw.Elapsed.TotalSeconds-stamp>.09)m.u=m.v=0;
  m.mode=2;Capture=false;
 }
 void Open(){gui.Show();Render();gui.Activate();}
 void Quit(){Save();tray.Visible=false;Application.Exit();}
 Moru(){
  bool fresh=!File.Exists(cfg);
  try{string[] a=File.ReadAllLines(cfg);int[] z=Array.ConvertAll(a[1].Split(','),int.Parse);if(z.Length==14)s=z;path=a[0];}catch{}
  if(!LoadGif(path)){ResetCrop();if(!LoadGif(""))throw new Exception("GIFを読み込めません");}
  FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;
  StartPosition=FormStartPosition.Manual;TransparencyKey=BackColor=Color.Fuchsia;Cursor=Cursors.Hand;
  ContextMenuStrip menu=new ContextMenuStrip();
  menu.Items.Add("設定を開く",null,(o,e)=>Open());menu.Items.Add("終了",null,(o,e)=>Quit());
  ContextMenuStrip=tray.ContextMenuStrip=menu;
  tray.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);tray.Text="もるちゃんのおさんぽ";tray.Visible=true;
  tray.MouseClick+=(o,e)=>{if(e.Button==MouseButtons.Left)Open();};
  RefreshPet();m.x=m.r.Right-m.w;m.y=m.r.Bottom-m.h/2;nx=m.x;ny=m.y;
  Build();timer.Interval=40;timer.Tick+=Tick;Tick(null,null);timer.Start();
  Shown+=(o,e)=>{if(fresh)Open();};
  FormClosed+=(o,e)=>{timer.Stop();tray.Dispose();cache.Dispose();if(clockImage!=null)clockImage.Dispose();gif.Dispose();mem.Dispose();};
  Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=(o,e)=>BeginInvoke((Action)RefreshPet);
 }
 T Add<T>(T c,string name,int x,int y,int w,int h) where T:Control{
  c.Text=name;c.SetBounds(x,y,w,h);gui.Controls.Add(c);return c;
 }
 Button Btn(string name,int x,int y,int w,Action fn){
  Button b=Add(new Button(),name,x,y,w,36);b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderColor=Color.FromArgb(190,207,196);
  b.Click+=(o,e)=>fn();return b;
 }
 void Slider(int j,string name,int y,int min,int max,string unit){
  Add(new Label(),name,24,y+3,105,26);var l=Add(new Label(),"",429,y+3,94,26);
  var t=Add(new TrackBar{Minimum=min,Maximum=max,Value=s[j],TickStyle=TickStyle.None,AutoSize=false},"",127,y,294,28);
  Action show=()=>l.Text=t.Value+unit;show();
  t.ValueChanged+=(o,e)=>{s[j]=t.Value;show();RefreshPet();};
 }
 void Toggle(int j,string name,int x,int y){
  var b=Add(new CheckBox{Checked=s[j]==1},name,x,y,234,30);
  b.CheckedChanged+=(o,e)=>{s[j]=b.Checked?1:0;RefreshPet();};
 }
 Rectangle fit;
 void Build(){
  gui.Text="もるちゃんのおさんぽ";gui.Icon=tray.Icon;gui.Font=new Font("Yu Gothic UI",10);
  gui.StartPosition=FormStartPosition.CenterScreen;gui.BackColor=Color.White;gui.ForeColor=Color.FromArgb(20,37,29);
  gui.FormBorderStyle=FormBorderStyle.FixedSingle;gui.MaximizeBox=false;gui.ClientSize=new Size(530,674);
  gui.FormClosing+=(o,e)=>{if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;gui.Hide();}};
  Add(new Label(),"もるちゃんのおさんぽ",22,14,275,38).Font=new Font("Yu Gothic UI",17,FontStyle.Bold);
  Add(meter,"CPU 計測中",303,24,220,26).ForeColor=Color.SeaGreen;
  Add(preview,"",24,61,482,130).BackColor=Color.FromArgb(235,247,236);
  preview.Paint+=(o,e)=>{
   Graphics g=e.Graphics;
   float k=Math.Min(216f/gif.Width,114f/gif.Height);int w=(int)(gif.Width*k),h=(int)(gif.Height*k);
   fit=new Rectangle(119-w/2,65-h/2,w,h);g.DrawImage(gif,fit);
   g.DrawRectangle(Pens.SeaGreen,fit.X+s[10]*w/100,fit.Y+s[11]*h/100,s[12]*w/100,s[13]*h/100);
   g.DrawLine(Pens.Silver,240,14,240,116);
   Draw(g,363,65,0,Math.Min(1,114f/Math.Max(m.h,m.w)));
  };
  preview.MouseDown+=(o,e)=>{selecting=fit.Contains(e.Location);anchor=e.Location;};
  preview.MouseUp+=(o,e)=>{if(!selecting)return;selecting=false;
   int x=(int)Walk.C(100*(e.X-fit.Left)/fit.Width,0,100),y=(int)Walk.C(100*(e.Y-fit.Top)/fit.Height,0,100);
   int a=(anchor.X-fit.Left)*100/fit.Width,b=(anchor.Y-fit.Top)*100/fit.Height;
   if(Math.Abs(x-a)<3||Math.Abs(y-b)<3)return;
   s[10]=Math.Min(x,a);s[11]=Math.Min(y,b);s[12]=Math.Abs(x-a);s[13]=Math.Abs(y-b);RefreshPet();};
  Add(new Label(),"左の絵をドラッグで切り抜き　　　　　表示プレビュー",25,195,475,24);
  Btn("GIFを開く",24,223,149,()=>{using(var f=new OpenFileDialog{Filter="GIF|*.gif"})if(f.ShowDialog(gui)==DialogResult.OK){
   if(!LoadGif(f.FileName)){MessageBox.Show("GIFが大きすぎるか、読み込めません。");return;} ResetCrop();RefreshPet();}});
  Btn("切り抜き解除",184,223,150,()=>{ResetCrop();RefreshPet();});
  Btn("もるに戻す",345,223,161,()=>{LoadGif("");ResetCrop();RefreshPet();});
  Slider(0,"歩く速さ",279,5,500," px/s");Slider(1,"表示サイズ",319,32,320," px");Slider(2,"モザイク",359,0,20,"");
  Toggle(3,"時計の付箋を引く",24,393);Toggle(4,"GIFを左右反転",271,393);
  Add(new Label(),"歩く画面",24,439,108,24);var screens=Add(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},"",138,434,368,34);
  foreach(var screen in Screen.AllScreens)screens.Items.Add((screens.Items.Count+1)+"    "+screen.Bounds.Width+" × "+screen.Bounds.Height);
  screens.SelectedIndex=Math.Min(s[5],screens.Items.Count-1);screens.SelectedIndexChanged+=(o,e)=>{s[5]=screens.SelectedIndex;RefreshPet();};
  for(int i=0;i<4;i++){
   Add(new Label(),new[]{"左 %","上 %","幅 %","高さ %"}[i],24+i*123,474,96,22);
   nums[i]=Add(new NumericUpDown{Minimum=i<2?0:20,Maximum=100},"",24+i*123,497,112,29);nums[i].Value=s[i+6];
  }
  Btn("範囲を適用",24,536,150,()=>{
   if(nums[0].Value+nums[2].Value>100||nums[1].Value+nums[3].Value>100){MessageBox.Show("左＋幅、上＋高さは100%以内です。");return;}
   for(int i=0;i<4;i++)s[i+6]=(int)nums[i].Value;RefreshPet();});
  Btn("全画面",184,536,120,()=>{for(int i=0;i<4;i++)nums[i].Value=s[i+6]=i<2?0:100;RefreshPet();});
  var login=Add(new CheckBox(),"ログイン時に自動起動",24,583,445,28);
  using(var key=Registry.CurrentUser.OpenSubKey(RK))login.Checked=key!=null&&key.GetValue("MoruWalk")!=null;
  login.Click+=(o,e)=>{try{using(var key=Registry.CurrentUser.CreateSubKey(RK)){if(login.Checked)key.SetValue("MoruWalk","\""+Application.ExecutablePath+"\"");else key.DeleteValue("MoruWalk",false);}}
   catch(Exception err){login.Checked=!login.Checked;MessageBox.Show(err.Message);}};
  Btn("終了",24,621,135,Quit);Btn("設定を閉じる",313,621,193,()=>gui.Hide()).BackColor=Color.FromArgb(0,200,83);
 }
}
