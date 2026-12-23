#import <Cocoa/Cocoa.h>
#import <math.h>
#define D NSUserDefaults.standardUserDefaults
#define R NSMakeRect
#define P NSMakePoint
#define A NSApplication.sharedApplication
static NSWindow *pet,*tagWin,*panel;
static NSStatusItem *status;
static NSBitmapImageRep *rep;
static NSImage *full,*pic;
static NSSlider *sl[3];
static NSTextField *lab[3],*num[4];
static NSButton *clockBox,*flip,*login;
static NSPopUpButton *screens;
static id owner;
static NSView *preview;
static NSRect zone,cut,fit;
static NSInteger count,idx,edge,mode;
static double x,y,vx,vy,w,h,ox,oy,stamp,last,nx,ny,elapsed,delay;

static NSString *asset,*plist;
static double clip(double n,double a,double b){return MAX(a,MIN(b,n));}
static double now(void){return NSProcessInfo.processInfo.systemUptime;}
static double turn,angle,entry;
static const double HALF=1.5707963267948966;
static double margin(void){
 double q=MIN(1.55*MAX(w,h),MIN(zone.size.width,zone.size.height)*.49);
 return q-sqrt(q*q-w*w*.25)+h*.5;
}
static void limits(void){
 double a=(edge%2?h:w)/2,b=(edge%2?w:h)/2;
 x=clip(x,NSMinX(zone)+MAX(a,margin()+1),NSMaxX(zone)-a);y=clip(y,NSMinY(zone)+margin(),NSMaxY(zone)-b);
}
static void motion(double dt){
 if(mode){turn=angle=0;limits();}
 if(mode==1)return;
 if(mode==2){
  while(dt>0){
   double t=MIN(dt,.004);dt-=t;vy-=1900*t;x+=vx*t;y+=vy*t;
   if(x<NSMinX(zone)+MAX(w/2,margin()+1)||x>NSMaxX(zone)-w/2)vx*=-.56;
   if(y>NSMaxY(zone)-h/2)vy=-fabs(vy)*.5;
   if(y<=NSMinY(zone)+margin()){vy*=-.5;vx*=.62;if(fabs(vy)<110){mode=0;vx=vy=0;y=NSMinY(zone)+margin();break;}}
   limits();
  }return;
 }
 double speed=sl[0].doubleValue,X=x,Y=-y,left=NSMinX(zone),right=NSMaxX(zone),top=-NSMaxY(zone),bottom=-NSMinY(zone);
  double q=MIN(1.55*MAX(w,h),MIN(right-left,bottom-top)*.49);
  double radius=sqrt(q*q-w*w*.25)-h*.5;
  double pad=q-radius;
  double d=dt*speed;
  for(int it=0;it<12;it++){
   double ar=radius;
   if(edge==0){
    if(turn==0)entry=MIN(radius,MAX(1.,X-left-pad));
    ar=MIN(radius,MAX(1.,entry));
   }
   double cx=(edge<2?left+pad+ar:right-pad-ar);
   double cy=(edge==0||edge==3?bottom-pad-ar:top+pad+ar);
   double base=edge*HALF;
   if(turn==0){
    double gap=edge==0?X-cx:edge==1?Y-cy:edge==2?cx-X:cy-Y;
    double rem=MAX(0.,gap-d);
    X=cx-ar*sin(base)+rem*cos(base);
    Y=cy+ar*cos(base)+rem*sin(base);
    if(rem>0)break;
    d-=MAX(0.,gap);
   }
   double len=(HALF-turn)*ar;
   turn=MIN(HALF,turn+d/ar);
   X=cx-ar*sin(base+turn);
   Y=cy+ar*cos(base+turn);
   if(d<len)break;
   d-=len;edge=(edge+1)%4;turn=0;
  }
  angle=edge*HALF+turn;
 x=X;y=-Y;
}
static void render(void){
 if(count>1)[rep setProperty:NSImageCurrentFrame withValue:@(idx)];
 delay=MAX(.02,[[rep valueForProperty:NSImageCurrentFrameDuration] doubleValue]);
 full=[[NSImage alloc]initWithCGImage:rep.CGImage size:NSMakeSize(rep.pixelsWide,rep.pixelsHigh)];
 int k=1+sl[2].intValue;
 NSSize z=NSMakeSize(MAX(1,floor(w/k)),MAX(1,floor(h/k)));
 NSBitmapImageRep *bitmap=[[NSBitmapImageRep alloc]initWithBitmapDataPlanes:NULL pixelsWide:z.width pixelsHigh:z.height bitsPerSample:8 samplesPerPixel:4 hasAlpha:YES isPlanar:NO colorSpaceName:NSDeviceRGBColorSpace bytesPerRow:0 bitsPerPixel:0];
 [NSGraphicsContext saveGraphicsState];
 NSGraphicsContext.currentContext=[NSGraphicsContext graphicsContextWithBitmapImageRep:bitmap];
 [full drawInRect:R(0,0,z.width,z.height) fromRect:R(cut.origin.x*full.size.width,cut.origin.y*full.size.height,cut.size.width*full.size.width,cut.size.height*full.size.height) operation:NSCompositingOperationCopy fraction:1];
 [NSGraphicsContext restoreGraphicsState];
 pic=[[NSImage alloc]initWithCGImage:bitmap.CGImage size:z];
 [preview setNeedsDisplay:YES];[pet.contentView setNeedsDisplay:YES];
}
static void update(void){
 NSArray *arr=NSScreen.screens;NSInteger i=screens.indexOfSelectedItem;
 if(!arr.count)return;
 NSRect g=[arr[i>=0&&i<arr.count?i:0] frame];
 NSArray *a=[D arrayForKey:@"area"];
 zone=R(g.origin.x+g.size.width*[a[0] doubleValue]/100,NSMaxY(g)-g.size.height*([a[1] doubleValue]+[a[3] doubleValue])/100,g.size.width*[a[2] doubleValue]/100,g.size.height*[a[3] doubleValue]/100);
 w=rep.pixelsWide*cut.size.width;h=rep.pixelsHigh*cut.size.height;
 double scale=MIN(sl[1].doubleValue,floor(MIN(zone.size.width,zone.size.height)*.65))/MAX(w,h);
 w=MAX(1,round(w*scale));h=MAX(1,round(h*scale));
 [D setObject:NSStringFromRect(cut) forKey:@"crop"];
 [D setObject:@[@(sl[0].intValue),@(sl[1].intValue),@(sl[2].intValue),@(clockBox.state),@(flip.state),@(MAX(0,i))] forKey:@"opts"];
 for(int j=0;j<3;j++)lab[j].stringValue=[NSString stringWithFormat:@"%d %@",sl[j].intValue,@[@"pt/s",@"pt",@""][j]];
 render();
}
static BOOL load(NSString *path){
 NSData *data=[NSData dataWithContentsOfFile:path];
 if(data.length<10||data.length>33554432||memcmp(data.bytes,"GIF8",4))return NO;
 NSBitmapImageRep *r=[[NSBitmapImageRep alloc]initWithData:data];
 NSInteger n=MAX(1,[[r valueForProperty:NSImageFrameCount] integerValue]);
 if(!r||r.pixelsWide*r.pixelsHigh*n>64000000||!r.pixelsWide||!r.pixelsHigh)return NO;
 rep=r;idx=0;count=n;elapsed=0;[D setObject:[path isEqual:asset]?@"":path forKey:@"file"];return YES;
}
static void draw(double X,double Y,double side,double factor){
 [NSGraphicsContext saveGraphicsState];
 NSAffineTransform *tr=[NSAffineTransform transform];[tr translateXBy:X yBy:Y];[tr rotateByDegrees:-90*side];[tr scaleXBy:flip.state?-factor:factor yBy:factor];[tr concat];
 NSGraphicsContext.currentContext.imageInterpolation=sl[2].intValue?NSImageInterpolationNone:NSImageInterpolationHigh;
 [pic drawInRect:R(-w/2,-h/2,w,h)];[NSGraphicsContext restoreGraphicsState];
}
@interface View:NSView
@property int kind;
@end
@implementation View
-(BOOL)acceptsFirstMouse:(NSEvent*)event{return YES;}
-(void)drawRect:(NSRect)dirty{
 [[NSColor clearColor]setFill];NSRectFillUsingOperation(self.bounds,NSCompositingOperationCopy);
 if(self.kind==1){
  NSPoint a=P(x-tagWin.frame.origin.x-(-cos(angle))*w*.43,y-tagWin.frame.origin.y-sin(angle)*w*.43),b=P(nx-tagWin.frame.origin.x,ny-tagWin.frame.origin.y);
  NSBezierPath *path=[NSBezierPath bezierPath];[path moveToPoint:a];[path curveToPoint:b controlPoint1:a controlPoint2:P(b.x,b.y-25)];
  [[NSColor brownColor]setStroke];path.lineWidth=1.5;[path stroke];
  [[NSColor colorWithRed:1 green:.93 blue:.63 alpha:1]setFill];
  NSBezierPath *paper=[NSBezierPath bezierPathWithRoundedRect:R(b.x-31,b.y-16,62,32) xRadius:3 yRadius:3];[paper fill];[paper stroke];
  [[NSColor systemOrangeColor]setFill];NSRectFill(R(b.x-9,b.y+12,18,5));
  static NSDateFormatter *formatter;if(!formatter){formatter=[NSDateFormatter new];formatter.locale=[NSLocale localeWithLocaleIdentifier:@"en_US_POSIX"];formatter.dateFormat=@"HH:mm";}
  [[formatter stringFromDate:[NSDate date]]drawAtPoint:P(b.x-23,b.y-10) withAttributes:@{NSFontAttributeName:[NSFont monospacedDigitSystemFontOfSize:16 weight:NSFontWeightSemibold],NSForegroundColorAttributeName:NSColor.brownColor}];
 }else if(self.kind==2){
  [[NSColor colorWithRed:.90 green:.96 blue:.92 alpha:1]setFill];[[NSBezierPath bezierPathWithRoundedRect:self.bounds xRadius:12 yRadius:12]fill];
  double f=MIN(210/full.size.width,120/full.size.height);
  fit=R(119-full.size.width*f/2,69-full.size.height*f/2,full.size.width*f,full.size.height*f);
  [full drawInRect:fit];[[NSColor systemGreenColor]setStroke];
  [NSBezierPath strokeRect:R(fit.origin.x+cut.origin.x*fit.size.width,fit.origin.y+cut.origin.y*fit.size.height,cut.size.width*fit.size.width,cut.size.height*fit.size.height)];
  draw(360,69,0,MIN(1,118/MAX(w,h)));
 }else draw(NSMidX(self.bounds),NSMidY(self.bounds),angle/HALF,1);
}
static NSPoint start;
-(void)mouseDown:(NSEvent*)e{
 if(self.kind==2){start=[self convertPoint:e.locationInWindow fromView:nil];return;}
 NSPoint p=NSEvent.mouseLocation;mode=1;edge=0;turn=angle=0;ox=p.x-x;oy=p.y-y;stamp=now();vx=vy=0;
}
-(void)mouseDragged:(NSEvent*)e{
 if(self.kind==2){
  if(!NSPointInRect(start,fit))return;
  NSPoint p=[self convertPoint:e.locationInWindow fromView:nil];
  NSRect q=NSIntersectionRect(fit,R(MIN(start.x,p.x),MIN(start.y,p.y),fabs(start.x-p.x),fabs(start.y-p.y)));
  if(q.size.width>4&&q.size.height>4){cut=R((q.origin.x-fit.origin.x)/fit.size.width,(q.origin.y-fit.origin.y)/fit.size.height,q.size.width/fit.size.width,q.size.height/fit.size.height);update();}return;
 }
 NSPoint p=NSEvent.mouseLocation;double dt=MAX(.006,now()-stamp);stamp=now();
 vx=clip(.5*vx+.5*(p.x-ox-x)/dt,-2000,2000);vy=clip(.5*vy+.5*(p.y-oy-y)/dt,-1800,1800);
 x=p.x-ox;y=p.y-oy;
}
-(void)mouseUp:(NSEvent*)e{if(!self.kind){if(now()-stamp>.09)vx=vy=0;mode=2;}}
-(void)rightMouseDown:(NSEvent*)e{if(!self.kind)[NSMenu popUpContextMenu:status.menu withEvent:e forView:self];}
@end
static id add(NSView *v,int X,int Y,int W,int H){
 v.frame=R(X,Y,W,H);[panel.contentView addSubview:v];return v;
}
static NSTextField *label(NSString *t,int X,int Y,int W){
 return add([NSTextField labelWithString:t],X,Y,W,24);
}
static NSButton *button(NSString *name,SEL action,int X,int Y,int W){
 return add([NSButton buttonWithTitle:name target:owner action:action],X,Y,W,34);
}
static NSWindow *layer(int k){
 NSWindow *win=[[NSWindow alloc]initWithContentRect:R(0,0,100,100) styleMask:NSWindowStyleMaskBorderless backing:NSBackingStoreBuffered defer:NO];
 win.backgroundColor=NSColor.clearColor;win.opaque=NO;win.hasShadow=NO;win.level=NSStatusWindowLevel;win.ignoresMouseEvents=k==1;
 win.collectionBehavior=NSWindowCollectionBehaviorCanJoinAllSpaces|NSWindowCollectionBehaviorFullScreenAuxiliary|NSWindowCollectionBehaviorIgnoresCycle;
 View *v=[View new];v.kind=k;win.contentView=v;return win;
}
static void alert(NSString *msg){
 NSAlert *a=[NSAlert new];a.messageText=msg;[a runModal];
}
@interface Controller:NSObject<NSApplicationDelegate>
@end
@implementation Controller
-(void)show:(id)sender{[A activateIgnoringOtherApps:YES];[panel makeKeyAndOrderFront:nil];}
-(BOOL)applicationShouldHandleReopen:(NSApplication*)app hasVisibleWindows:(BOOL)b{[self show:nil];return YES;}
-(void)quit:(id)sender{[A terminate:nil];}
-(void)change:(id)sender{update();}
-(void)reset:(id)sender{cut=R(0,0,1,1);update();}
-(void)restore:(id)sender{load(asset);flip.state=0;[self reset:nil];}
-(void)pick:(id)sender{
 NSOpenPanel *p=[NSOpenPanel openPanel];p.allowedFileTypes=@[@"gif"];
 if([p runModal]==NSModalResponseOK){
  if(load(p.URL.path))[self reset:nil];else alert(@"GIFを読み込めません。形式とサイズを確認してください。");
 }
}
-(void)apply:(id)sender{
 int a=num[0].intValue,b=num[1].intValue,c=num[2].intValue,d=num[3].intValue;
 if(a<0||b<0||c<20||d<20||a>80||b>80||c>100-a||d>100-b){alert(@"幅と高さは20%以上、左＋幅と上＋高さは100%以内にしてください。");return;}
 [D setObject:@[@(a),@(b),@(c),@(d)] forKey:@"area"];update();
}
-(void)whole:(id)sender{for(int i=0;i<4;i++)num[i].intValue=i<2?0:100;[self apply:nil];}
-(void)hide:(id)sender{[panel orderOut:nil];}
-(void)autoStart:(id)sender{
 NSFileManager *fm=NSFileManager.defaultManager;BOOL ok=NO;
 if(login.state){
  NSString *path=NSBundle.mainBundle.bundlePath;
  if([path hasPrefix:@"/Volumes/"]||[path containsString:@"/AppTranslocation/"]){alert(@"アプリケーションにコピーしてから開き直してください。");login.state=0;return;}
  [fm createDirectoryAtPath:plist.stringByDeletingLastPathComponent withIntermediateDirectories:YES attributes:nil error:nil];
  ok=[@{@"Label":@"jp.niiza.moruwalk",@"ProgramArguments":@[@"/usr/bin/open",path],@"RunAtLoad":@YES} writeToFile:plist atomically:YES];
 }else ok=![fm fileExistsAtPath:plist]||[fm removeItemAtPath:plist error:nil];
 if(!ok){login.state=!login.state;alert(@"自動起動の変更を保存できません。");}
}
-(void)tick:(id)sender{
 double t=now(),dt=MIN(.08,t-last);last=t;motion(dt);elapsed+=dt;
 if(elapsed>=delay){elapsed=fmod(elapsed,delay);idx=(idx+1)%count;render();}
 double a=ceil(fabs(cos(angle))*w+fabs(sin(angle))*h)+2,b=ceil(fabs(sin(angle))*w+fabs(cos(angle))*h)+2;
 [pet setFrame:R(round(x-a/2),round(y-b/2),a,b) display:YES];
 if(!clockBox.state){if(tagWin.visible)[tagWin orderOut:nil];nx=x;ny=y;return;}
 double f=1-exp(-11*dt),dist=w*.44+76;
 nx+=f*(clip(x-dist*(-cos(angle)),NSMinX(zone)+34,NSMaxX(zone)-34)-nx);
 ny+=f*(clip(y-dist*sin(angle),NSMinY(zone)+20,NSMaxY(zone)-20)-ny);
 [tagWin setFrame:NSInsetRect(R(MIN(x,nx),MIN(y,ny),fabs(nx-x),fabs(ny-y)),-w/2-36,-w/2-26) display:NO];
 [tagWin.contentView setNeedsDisplay:YES];
 if(!tagWin.visible)[tagWin orderWindow:NSWindowBelow relativeTo:pet.windowNumber];
}
-(void)displays:(id)sender{
 NSInteger prev=MAX(0,screens.indexOfSelectedItem);[screens removeAllItems];
 int i=0;for(NSScreen *s in NSScreen.screens)[screens addItemWithTitle:[NSString stringWithFormat:@"%d   %@    %.0f × %.0f",++i,s.localizedName,s.frame.size.width,s.frame.size.height]];
 if(i)[screens selectItemAtIndex:MIN(prev,i-1)];
 if(rep)update();
}
-(void)applicationDidFinishLaunching:(NSNotification*)note{
 owner=self;
 [D registerDefaults:@{@"opts":@[@90,@118,@0,@1,@0,@0],@"area":@[@0,@0,@100,@100]}];
 asset=[NSBundle.mainBundle pathForResource:@"Moru" ofType:@"gif"];
 plist=[@"~/Library/LaunchAgents/jp.niiza.moruwalk.plist" stringByExpandingTildeInPath];
 NSArray *opts=[D arrayForKey:@"opts"];
 status=[NSStatusBar.systemStatusBar statusItemWithLength:NSVariableStatusItemLength];
 NSImage *icon=[[NSImage alloc]initWithContentsOfFile:asset];icon.size=NSMakeSize(24,18);
 status.button.image=icon;status.button.toolTip=@"もるちゃんのおさんぽ";
 NSMenu *menu=[NSMenu new];
 [menu addItemWithTitle:@"設定を開く" action:@selector(show:) keyEquivalent:@","].target=self;
 [menu addItemWithTitle:@"終了" action:@selector(quit:) keyEquivalent:@"q"].target=self;status.menu=menu;
 panel=[[NSWindow alloc]initWithContentRect:R(0,0,530,644) styleMask:NSWindowStyleMaskTitled|NSWindowStyleMaskClosable|NSWindowStyleMaskMiniaturizable backing:NSBackingStoreBuffered defer:NO];
 panel.title=@"MoruWalk";panel.releasedWhenClosed=NO;[panel center];
 label(@"もるちゃんのおさんぽ",24,600,390).font=[NSFont boldSystemFontOfSize:20];
 label(@"MORU  /  01",418,597,98).textColor=NSColor.systemGreenColor;
 View *p=[View new];p.kind=2;preview=add(p,24,454,482,138);
 label(@"左の絵をドラッグで切り抜き",42,426,230);label(@"表示プレビュー",331,426,160);
 button(@"GIFを開く",@selector(pick:),20,392,155);button(@"切り抜き解除",@selector(reset:),184,392,160);button(@"もるに戻す",@selector(restore:),350,392,160);
 for(int i=0;i<3;i++){
  int Y=351-39*i;label(@[@"歩く速さ",@"表示サイズ",@"モザイク"][i],26,Y,105);
  sl[i]=add([NSSlider sliderWithValue:[opts[i] doubleValue] minValue:(int[]){5,32,0}[i] maxValue:(int[]){500,320,20}[i] target:self action:@selector(change:)],139,Y+2,273,25);
  lab[i]=label(@"",426,Y,100);
 }
 clockBox=add([NSButton checkboxWithTitle:@"時計の付箋を引く" target:self action:@selector(change:)],24,239,230,27);
 flip=add([NSButton checkboxWithTitle:@"GIFを左右反転" target:self action:@selector(change:)],272,239,226,27);
 clockBox.state=[opts[3] intValue];flip.state=[opts[4] intValue];
 label(@"歩く画面",26,203,110);screens=add([NSPopUpButton new],137,202,372,30);
 [self displays:nil];[screens selectItemAtIndex:MIN([opts[5] integerValue],screens.numberOfItems-1)];
 screens.target=self;screens.action=@selector(change:);
 for(int i=0;i<4;i++){
  label(@[@"左 %",@"上 %",@"幅 %",@"高さ %"][i],26+123*i,173,100);
  num[i]=add([NSTextField textFieldWithString:@""],26+123*i,147,106,25);num[i].intValue=[[D arrayForKey:@"area"][i] intValue];
 }
 button(@"範囲を適用",@selector(apply:),20,106,156);button(@"全画面",@selector(whole:),184,106,120);
 login=add([NSButton checkboxWithTitle:@"ログイン時に自動起動" target:self action:@selector(autoStart:)],24,73,396,28);
 login.state=[NSFileManager.defaultManager fileExistsAtPath:plist];
 button(@"終了",@selector(quit:),20,19,110);
 button(@"設定を閉じる",@selector(hide:),330,19,180).keyEquivalent=@"\r";
 cut=NSRectFromString([D stringForKey:@"crop"]?:@"");
 NSString *file=[D stringForKey:@"file"];
 if(!file.length||!load(file)){if(file.length)cut=NSZeroRect;if(!load(asset)){alert(@"Moru.gif が見つかりません。");[A terminate:nil];return;}}
 if(NSIsEmptyRect(cut))cut=R(0,0,1,1);
 pet=layer(0);tagWin=layer(1);update();
 nx=x=NSMaxX(zone)-w;ny=y=NSMinY(zone)+h/2;
 last=now();[self tick:nil];[pet orderFrontRegardless];
 [NSNotificationCenter.defaultCenter addObserver:self selector:@selector(displays:) name:NSApplicationDidChangeScreenParametersNotification object:nil];
 [NSRunLoop.mainRunLoop addTimer:[NSTimer timerWithTimeInterval:1.0/60 target:self selector:@selector(tick:) userInfo:nil repeats:YES] forMode:NSRunLoopCommonModes];
 if(![D boolForKey:@"welcome"]){[self show:nil];[D setBool:YES forKey:@"welcome"];}
}
@end
int main(void){@autoreleasepool{[A setActivationPolicy:NSApplicationActivationPolicyAccessory];owner=[Controller new];[A setDelegate:owner];[A run];}return 0;}
