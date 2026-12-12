using System.Runtime.InteropServices;
using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Xml.Serialization;
using System.Speech.Synthesis;
using System.Reflection;
using System.Text;
using System.Threading;

public class Word {
 public string Name,Meaning,Sound,Example;
 public Word(string line){
  var a=line.Split('\t');
  Name=a[0].Trim();
  if(a.Length>=6 && a[3].Contains("::")){
   Sound=a[2];
   Meaning=string.Join("  ",a[3].Split('¦').Select(p=>p.Split(new[]{"::"},StringSplitOptions.None)).Where(p=>p.Length>1).Select(p=>p[0]+". "+p[1]));
   Example=a[5].Split('¦')[0].Replace("::","\n");
  }else if(a.Length>=2) Meaning=a[1].Trim();
 }
}
public class Record {
 public int Deck;
 public string Name,History="";
 public int Level,Errors;
 public DateTime First,Last,Due;
 public bool Pending;
 public void Mark(DateTime date,bool correct){
  date=date.Date;
  if(Last>=date)return;
  if(Level==0 && First==DateTime.MinValue){
   First=Last=date; Level=1; Due=date.AddDays(2); return;
  }
  Last=date;
  History+=correct?"1":"0";
  if(History.Length>10)History=History.Substring(1);
  if(!correct){
   Errors++;Pending=true;
   Level=History.EndsWith("00")?0:Math.Max(0,Level-2);
   Due=date.AddDays(1);return;
  }
  Level=Math.Min(8,Level+1);
  int[] gaps={1,2,4,7,15,30,60,120,180};
  double rate=History.Length<5?0:History.Count(c=>c=='0')/(double)History.Length;
  Due=date.AddDays(Math.Max(1,Math.Round(gaps[Level]*(1-rate))));
 }
}
public class State {
 public int Deck;
 public bool Testing;
 public DateTime ModeDay;
 public int Mode=2,Minutes=5,Goal=30,Alpha=100;
 public bool Pin=true;
 public int X=int.MinValue,Y;
 public List<Record> Records=new List<Record>();
 public List<string> Extra=new List<string>();
}
class FloatCard:Form {
 static string folder=AppDomain.CurrentDomain.BaseDirectory;
 static string file=Path.Combine(folder,"WordFloat.xml");
 static XmlSerializer xml=new XmlSerializer(typeof(State));
 State data;
 List<Word> words=new List<Word>();
 Random rng=new Random();
 Word current;
 Record record;
 NotifyIcon tray=new NotifyIcon();
 System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=500};
 DateTime wake=DateTime.MaxValue,day;
 bool paused,feedback;
 Color ink=Color.FromArgb(31,47,65),green=Color.FromArgb(0,113,94),muted=Color.FromArgb(90,108,125);
 SpeechSynthesizer speaker;
 
 static string Resource(string name){
  using(var s=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name)))return s.ReadToEnd();
 }
 void Save(){
  using(var f=File.Create(file+".tmp"))xml.Serialize(f,data);
  if(File.Exists(file))File.Replace(file+".tmp",file,file+".bak");else File.Move(file+".tmp",file);
 }
 static State Read(string path){
  using(var f=File.OpenRead(path))return (State)xml.Deserialize(f);
 }
 static readonly string[] names={"六级 CET-6","四级 CET-4","考研英语","雅思 IELTS","自定义词库"};
 static readonly string[] resources={"cet","cet4","graduate","ielts"};
 IEnumerable<Record> ActiveRecords {get{return data.Records.Where(r=>r.Deck==data.Deck);}}
 void SelectDeck(int index){
  words=index==4?data.Extra.Select(l=>new Word(l)).ToList():LoadWords(index);
  data.Deck=index;
  reviewed.Clear();practice.Clear();practicing=false;
  record=null;feedback=false;wake=DateTime.MaxValue;
 }
 static List<Word> LoadWords(int index=0){
  return Resource(resources[index]).Split('\n').Where(l=>l.Contains("\t")).Select(l=>new Word(l.TrimEnd('\r'))).Where(w=>w.Name!=""&&!string.IsNullOrWhiteSpace(w.Meaning)).GroupBy(w=>w.Name,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).ToList();
 }
 static string rm=Path.Combine(folder,"Rainmeter","Rainmeter.exe");
 static string skin=Path.Combine(folder,"Rainmeter","Skins","WordFloat","WordFloat.ini");
 const string channel="WordFloat.Rainmeter.Engine.v1";
 const int command=0x8051;
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls,string name);
 [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
 int revision=new Random().Next(1000,100000000);
 bool dirty,hidden;
 float density=1.5f;
 int logicalHeight;
 void Bang(string args){
  var start=new System.Diagnostics.ProcessStartInfo(rm,args){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(rm)};
  start.EnvironmentVariables["__COMPAT_LAYER"]="HIGHDPIAWARE";
  using(var proc=System.Diagnostics.Process.Start(start)){
   if(args=="" && !proc.HasExited){try{proc.WaitForInputIdle(2500);}catch(InvalidOperationException){}}
  }
 }
 static string Safe(string t){
  return (t??"").Replace("\r","").Replace("[","［").Replace("]","］").Replace("#","＃").Replace("\n","#CRLF#");
 }
 void Render(){
  dirty=false;revision++;
  var b=new StringBuilder();
  b.AppendLine("[Rainmeter]\nUpdate=1000\nAccurateText=1\nDynamicWindowSize=1\nOnRefreshAction=[!SetTransparency "+(data.Alpha*255/100)+"]");
  b.AppendLine("[Card]\nMeter=Shape\nShape=Rectangle 0,0,474,"+(logicalHeight==273?410:450)+",26 | Fill Color 22,34,49,241 | StrokeWidth 0");
  for(int i=0;i<pieces.Count;i++){
   var p=pieces[i];var box=p.Bounds;
   int x=Scale(box.X),y=Scale(box.Y),w=Scale(box.Width),h=Scale(box.Height);
   bool active=p.Color==green;
   if(p.Click!=null&&(box.Y>140||active)){
    b.AppendLine("[Tile"+i+"]\nMeter=Shape\nX="+x+"\nY="+y);
    b.AppendLine("Shape=Rectangle 0,0,"+w+","+h+",13 | StrokeWidth 0 | Fill Color "+(active?"44,100,95,205":"55,73,89,220"));
   }
   b.AppendLine("[Item"+i+"]\nMeter=String\nX="+(x+w/2)+"\nY="+(y+h/2)+"\nW="+w+"\nH="+h);
   b.AppendLine("StringAlign=CenterCenter\nAntiAlias=1\nClipString=1\nFontFace=Microsoft YaHei UI");
   b.AppendLine("FontSize="+Math.Round(p.Size*1.33)+"\nStringStyle="+(p.Bold?"Bold":"Normal"));
   b.AppendLine("FontColor="+p.Color.R+","+p.Color.G+","+p.Color.B+"\nText="+Safe(p.Text));
   if(p.Click!=null){
    b.AppendLine("SolidColor=0,0,0,1");
    b.AppendLine("LeftMouseUpAction=[\""+Application.ExecutablePath+"\" "+revision+" "+i+"]");
    b.AppendLine("MouseOverAction=[!SetOption Item"+i+" FontColor 126,255,211][!UpdateMeter Item"+i+"][!Redraw]");
    b.AppendLine("MouseLeaveAction=[!SetOption Item"+i+" FontColor "+p.Color.R+","+p.Color.G+","+p.Color.B+"][!UpdateMeter Item"+i+"][!Redraw]");
   }
  }
  File.WriteAllText(skin+".tmp",b.ToString(),Encoding.Unicode);
  if(File.Exists(skin))File.Replace(skin+".tmp",skin,null);else File.Move(skin+".tmp",skin);
 }
 static int Scale(int n){return (int)Math.Round(n*474.0/386);}
 void UpdateSkin(){
  if(!dirty)return;
  Render();
  if(!hidden)Bang("!Refresh WordFloat");
 }
 void HideCard(){hidden=true;Bang("!Hide WordFloat");}
 void Reveal(){
  hidden=false;wake=DateTime.MaxValue;
  if(day!=DateTime.Today||feedback&&(practicing||record!=null&&!record.Pending))Next();
  if(dirty)Render();
  if(FindWindow(null,skin)==IntPtr.Zero)Bang("!ActivateConfig WordFloat");
  else Bang("[!Refresh WordFloat][!Show WordFloat]");
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==command){
   if(paused)return;
   int index=m.LParam.ToInt32();
   if(index==-1){Reveal();return;}
   if(index==-2){Quit();return;}
   if(m.WParam.ToInt32()!=revision||index<0||index>=pieces.Count||hidden)return;
   if(pieces[index].Click==null)return;
   pieces[index].Click();UpdateSkin();return;
  }
  base.WndProc(ref m);
 }
 void Quit(){
  timer.Stop();tray.Dispose();if(speaker!=null)speaker.Dispose();
  Bang("!Quit");Application.ExitThread();
 }
 public FloatCard(){
  Text=channel;ShowInTaskbar=false;
  data=File.Exists(file)?Read(file):new State();
  var imported=new HashSet<string>(data.Extra.Select(l=>new Word(l).Name));
  if(File.Exists(file)&&!File.ReadAllText(file).Contains("<Deck>"))foreach(var item in data.Records.Where(r=>r.Deck==0&&imported.Contains(r.Name)))item.Deck=4;
  SelectDeck(data.Deck);
  ink=Color.White;muted=Color.FromArgb(205,218,231);green=Color.FromArgb(167,252,220);
  tray.Icon=SystemIcons.Information;tray.Text="浮词";
  tray.ContextMenu=new ContextMenu();
  tray.ContextMenu.MenuItems.Add("显示桌面单词",delegate{Reveal();});
  tray.ContextMenu.MenuItems.Add("设置",delegate{Settings();UpdateSkin();});
  tray.ContextMenu.MenuItems.Add("退出浮词",delegate{Quit();});
  tray.DoubleClick+=delegate{Reveal();};tray.Visible=true;
  var hwnd=Handle;
  Next();Render();
  Bang("");
  var startup=new System.Windows.Forms.Timer{Interval=1600};
  startup.Tick+=delegate{startup.Stop();startup.Dispose();if(!hidden)Reveal();};
  startup.Start();
  timer.Tick+=delegate{
   if(paused)return;
   if(DateTime.Now>=wake)Reveal();
   else if(day!=DateTime.Today&&!hidden&&!feedback){Next();UpdateSkin();}
  };
  timer.Start();
 }
 class Piece{
  public string Text;public Rectangle Bounds;public float Size;public bool Bold;public Action Click;public Color Color;
 }
 List<Piece> pieces=new List<Piece>();
 void Add(string text,int x,int y,int w,int h,float size,Color color,bool bold,Action click){
  pieces.Add(new Piece{Text=text,Bounds=new Rectangle(x,y,w,h),Size=size,Bold=bold,Click=click,Color=color});
  dirty=true;
 }
 void LabelAt(string t,int x,int y,int w,int h,float size,Color color,bool bold=false){
  Add(t,x,y,w,h,size,color,bold,null);
 }
 void Btn(string t,int x,int y,int w,int h,Action click,bool main=false){
  Add(t,x,y,w,h,main?11:10,main?green:ink,true,click);
 }
 void Header(string title){
  pieces.Clear();
  tray.Text="浮词  ·  "+title;
  logicalHeight=!data.Testing && title!="今日进度"?273:300;
  Btn("学习",10,7,61,34,()=>SwitchMode(false),!data.Testing);
  Btn("测试",73,7,61,34,()=>SwitchMode(true),data.Testing);
  if(!data.Testing && ActiveRecords.Any(r=>r.Pending||r.Due<=day))title="有到期测试";
  LabelAt(title,135,7,137,34,9,muted);
  Btn("设置",273,7,59,34,Settings);
  Btn("−",335,7,40,34,HideCard);
 }
 Queue<Word> practice=new Queue<Word>();
 HashSet<string> reviewed=new HashSet<string>();
 int learnedCount;
 bool practicing;
 int total,correct;
 void SwitchMode(bool test){
  if(data.Testing==test)return;
  reviewed.Clear();
  data.Testing=test;
  data.ModeDay=DateTime.Today;
  practicing=false;
  practice.Clear();
  Save();Next();
 }
 void StartPractice(){
  var learned=new HashSet<string>(ActiveRecords.Select(r=>r.Name));
  var first=words.Where(w=>learned.Contains(w.Name)&&!reviewed.Contains(w.Name)).OrderBy(w=>rng.Next()).ToList();
  learnedCount=first.Count;
  var rest=words.Where(w=>!learned.Contains(w.Name)).OrderBy(w=>rng.Next());
  practice=new Queue<Word>(first.Concat(rest));
  total=practice.Count;correct=0;practicing=true;Next();
 }
 void Next(){
  day=DateTime.Today;feedback=false;wake=DateTime.MaxValue;
  var known=ActiveRecords.ToDictionary(r=>r.Name);
  var fresh=words.FirstOrDefault(w=>!known.ContainsKey(w.Name));
  var due=ActiveRecords.Where(r=>r.Pending||r.Due<=day).OrderByDescending(r=>r.Pending).ThenBy(r=>r.Due).ThenByDescending(r=>r.Errors).ToList();
  int count=ActiveRecords.Count(r=>r.First==day);
  if(data.ModeDay!=day){
   data.Testing=due.Count>0||data.Testing;
   data.ModeDay=day;reviewed.Clear();practicing=false;practice.Clear();
   Save();
  }
  record=null;
  if(data.Testing){
   if(due.Count>0){
    practicing=false;record=due.First();
    reviewed.Add(record.Name);
    Study(words.First(w=>w.Name==record.Name),"到期 "+due.Count);return;
   }
   if(!practicing && reviewed.Count>0){
    if(reviewed.Count<words.Count){StartPractice();return;}
    reviewed.Clear();
   }
   if(practicing&&practice.Count>0){
    int done=total-practice.Count;
    string stage=done<learnedCount?"已学 "+(done+1)+"/"+learnedCount:"词库 "+(done-learnedCount+1)+"/"+(total-learnedCount);
    Study(practice.Peek(),stage);return;
   }
   Header(names[data.Deck]);
   LabelAt(practicing?"答对 "+correct+" / "+total+" 题":"先测已学词，再测词库",10,66,366,60,16,ink,true);
   LabelAt("已学 "+known.Count+" 词   ·   未学 "+(words.Count-known.Count)+" 词",12,128,362,42,11,muted);
   LabelAt("每轮随机出题，不重复。自测不改变复习日期。",10,169,366,42,9,muted);
   Btn(practicing?"再测一轮":"开始测试",22,228,342,48,()=>{reviewed.Clear();StartPractice();},true);
   Btn("去学习",22,288,342,48,()=>SwitchMode(false));return;
  }
  if(fresh==null||count>=data.Goal){
   Header("今日进度");
   LabelAt("今日新词已完成",10,82,366,52,19,ink,true);
   LabelAt("新学 "+count+"  ·  复习 "+ActiveRecords.Count(r=>r.Last==day&&r.First<day)+"  ·  累计 "+known.Count,10,145,366,44,11,muted);
   if(fresh!=null)Btn("再学一个",22,245,342,46,()=>{Study(fresh,"额外学习");},true);
   Btn("收起到托盘",22,300,342,44,HideCard);return;
  }
  Study(fresh,names[data.Deck].Split(' ')[0]+" "+(count+1)+"/"+data.Goal);
 }
 void Study(Word w,string title){
  current=w;Header(title);
  LabelAt(w.Name,10,43,366,65,w.Name.Length>17?16:28,ink,true);
  if(!string.IsNullOrEmpty(w.Sound))LabelAt("/"+w.Sound+"/",63,106,260,31,11,muted);
  Btn("朗读",316,106,65,30,Speak);
  if(!practicing&&record==null)Details();
  else if(record!=null&&record.Pending)Wrong();
  else{
   var options=Options(data.Deck==4 && words.Where(v=>v.Meaning.Length<23).Select(v=>v.Meaning).Distinct().Take(4).Count()<4?words.Concat(LoadWords()).ToList():words,w,rng);
   for(int i=0;i<4;i++){
    var option=options[i];
    Btn(option.Meaning,15+i%2*181,153+i/2*76,175,70,()=>Answer(option==w));
   }
   Btn("我不知道",15,309,356,41,()=>Answer(false));
  }
 }
 static Word[] Options(List<Word> list,Word w,Random random){
  string pos=w.Meaning.Split('.')[0]+".";
  return list.Where(v=>v!=w&&v.Meaning.Length<23&&v.Meaning!=w.Meaning).OrderByDescending(v=>v.Meaning.StartsWith(pos)).ThenBy(v=>random.Next()).GroupBy(v=>v.Meaning).Take(3).Select(g=>g.First()).Concat(new[]{w}).OrderBy(v=>random.Next()).ToArray();
 }
 void Details(){
  LabelAt(current.Meaning,16,137,354,52,12,ink,true);
  if(data.Pin)LabelAt(current.Example,19,185,348,84,9.5f,muted);
  Btn("✓  我学过了",20,272,346,47,()=>{
   record=new Record{Name=current.Name,Deck=data.Deck};record.Mark(DateTime.Today,true);data.Records.Add(record);Save();Advance();
  },true);
 }
 void Advance(){
  Next();
  if(data.Mode==1 && (record!=null||practice.Count>0||pieces.Any(b=>b.Text!=null && b.Text.Contains("我学过了")))){
   wake=DateTime.Now.AddMinutes(data.Minutes);HideCard();
  }
 }
 void Answer(bool ok){
  if(practicing){
   practice.Dequeue();
   if(ok)correct++;
   Header("答对 "+correct+"/"+(total-practice.Count));feedback=true;
   LabelAt(current.Name,10,48,366,54,18,ink,true);
   LabelAt(ok?"✓  回答正确":"再记一次",10,105,366,37,12,ok?green:Color.PeachPuff,true);
   LabelAt(current.Meaning,15,145,356,60,12,ink,true);
   if(data.Pin)LabelAt(current.Example,18,209,350,82,9,muted);
   Btn(practice.Count>0?"下一词":"查看成绩",20,302,346,47,Advance,true);
   if(ok&&data.Mode==0)wake=DateTime.Now.AddSeconds(1.4);
   return;
  }
  record.Mark(DateTime.Today,ok);Save();
  Header("复习反馈");feedback=true;
  LabelAt(current.Name,10,49,366,51,18,ink,true);
  if(!ok){Wrong();return;}
  LabelAt("✓  回答正确",10,111,366,40,14,green,true);
  LabelAt(current.Meaning,15,155,356,72,12,ink);
  LabelAt("下次复习   "+record.Due.ToString("M 月 d 日"),10,235,366,33,10,muted);
  Btn("下一词  →",20,302,346,47,Advance,true);
  if(data.Mode==0)wake=DateTime.Now.AddSeconds(1.4);
 }
 void Wrong(){
  feedback=true;
  LabelAt("再记一次   ·   累计错误 "+record.Errors,15,138,356,30,10,Color.PeachPuff,true);
  LabelAt(current.Meaning,15,169,356,53,12,ink,true);
  if(data.Pin)LabelAt(current.Example,18,223,350,71,9,muted);
  Btn("重新记住了  ·  "+record.Due.ToString("M 月 d 日")+" 复习",20,302,346,47,()=>{record.Pending=false;Save();Advance();},true);
 }
 void Speak(){
  try{
   if(speaker==null){
    speaker=new SpeechSynthesizer();
    var voice=speaker.GetInstalledVoices().FirstOrDefault(v=>v.Enabled&&v.VoiceInfo.Culture.TwoLetterISOLanguageName=="en");
    if(voice!=null)speaker.SelectVoice(voice.VoiceInfo.Name);
   }
   speaker.SpeakAsyncCancelAll();speaker.SpeakAsync(current.Name);
  }catch{MessageBox.Show("请检查 Windows 语音包和音频设备。");}
 }
 void Settings(){
  paused=true;
  using(var f=new Form{Text="浮词 · 设置",ClientSize=new Size(365,428),StartPosition=FormStartPosition.CenterScreen,TopMost=true,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,Font=new Font("Microsoft YaHei UI",10)}){
   f.Controls.Add(new Label{Text="当前词库",Bounds=new Rectangle(18,21,95,30)});
   var deck=new ComboBox{Bounds=new Rectangle(115,17,231,35),DropDownStyle=ComboBoxStyle.DropDownList};
   deck.Items.AddRange(names);deck.SelectedIndex=data.Deck;f.Controls.Add(deck);
   var mode=new ComboBox{Bounds=new Rectangle(18,68,328,35),DropDownStyle=ComboBoxStyle.DropDownList};
   mode.Items.AddRange(new[]{"连续学习 · 答对后自动下一词","定时弹出 · 完成后暂时隐藏","常驻桌面 · 手动切换（默认）"});mode.SelectedIndex=data.Mode;f.Controls.Add(mode);
   var nums=new NumericUpDown[3];
   for(int i=0;i<3;i++){
    int y=115+42*i;
    f.Controls.Add(new Label{Text=new[]{"定时间隔（分钟）","每日新词数","不透明度（%）"}[i],Bounds=new Rectangle(20,y,190,30)});
    nums[i]=new NumericUpDown{Bounds=new Rectangle(230,y,110,30),Minimum=i==2?35:1,Maximum=i==2?100:1440,Value=new[]{data.Minutes,data.Goal,data.Alpha}[i]};
    f.Controls.Add(nums[i]);
   }
   var pin=new CheckBox{Text="显示例句",Checked=data.Pin,Bounds=new Rectangle(20,243,200,30)};f.Controls.Add(pin);
   var import=new Button{Text="导入词表",Bounds=new Rectangle(18,284,150,36)};
   import.Click+=delegate{int before=data.Extra.Count;Import(f);if(data.Extra.Count>before)deck.SelectedIndex=4;};f.Controls.Add(import);
   var about=new Button{Text="词库与许可",Bounds=new Rectangle(185,284,160,36)};
   about.Click+=delegate{MessageBox.Show(f,"KyleBing/english-vocabulary · 六级乱序\n当前共 "+words.Count+" 词\n"+Resource("license"),"词库许可");};f.Controls.Add(about);
   f.Controls.Add(new Label{Text="各词库独立记录进度。导入的词保存在自定义词库。",Bounds=new Rectangle(16,330,340,30),Font=new Font("Microsoft YaHei UI",9)});
   var save=new Button{Text="保存设置",Bounds=new Rectangle(18,366,327,42),DialogResult=DialogResult.OK};f.Controls.Add(save);
   save.Click+=delegate{
    if(deck.SelectedIndex==4 && data.Extra.Count==0){
     f.DialogResult=DialogResult.None;MessageBox.Show(f,"请先导入词表，再选择自定义词库。");
    }
   };
   f.Scale(new SizeF(density,density));
   if(f.ShowDialog()==DialogResult.OK){
    if(deck.SelectedIndex!=data.Deck||data.Deck==4)SelectDeck(deck.SelectedIndex);
    data.Mode=mode.SelectedIndex;data.Minutes=(int)nums[0].Value;data.Goal=(int)nums[1].Value;data.Alpha=(int)nums[2].Value;data.Pin=pin.Checked;Save();Next();
   }
  }
  paused=false;
 }
 void Import(Form owner){
  using(var dlg=new OpenFileDialog{Title="UTF-8 文本，每行 英文 + Tab 或逗号 + 中文释义",Filter="词表|*.txt;*.tsv;*.csv"}){
   if(dlg.ShowDialog(owner)!=DialogResult.OK)return;
   try{
    var seen=new HashSet<string>(data.Extra.Select(l=>new Word(l).Name),StringComparer.OrdinalIgnoreCase);
    var lines=new List<string>();
    foreach(string line in File.ReadAllLines(dlg.FileName,new UTF8Encoding(false,true))){
     var a=line.Split(new[]{'\t',',','，'},2);
     if(a.Length!=2)continue;
     string name=a[0].Trim(' ','"'),meaning=a[1].Trim(' ','"');
     if(name!=""&&meaning!=""&&seen.Add(name))lines.Add(name+"\t"+meaning.Replace('\t',' '));
    }
    data.Extra.InsertRange(0,lines);Save();
    MessageBox.Show(owner,"已加入 "+lines.Count+" 个新词，保存设置后优先学习。");
   }catch(Exception ex){MessageBox.Show(owner,ex.Message);}
  }
 }
 static void PrepareRainmeter(){
  var root=Path.GetDirectoryName(rm);
  if(System.Diagnostics.Process.GetProcessesByName("Rainmeter").Any(p=>!string.Equals(p.MainModule.FileName,rm,StringComparison.OrdinalIgnoreCase)))
   throw new InvalidOperationException("检测到另一个 Rainmeter 实例。请先退出该实例，再启动浮词。");
  if(!File.Exists(rm)){
   if(MessageBox.Show("首次运行需要从 GitHub 下载 Rainmeter 4.5.28，并安装便携版到当前文件夹。继续吗？","浮词",MessageBoxButtons.YesNo)!=DialogResult.Yes)throw new OperationCanceledException();
   var installer=Path.Combine(folder,"Rainmeter-"+Guid.NewGuid().ToString("N")+".exe");
   try{
    System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
    using(var client=new System.Net.WebClient())
     client.DownloadFile("https://github.com/rainmeter/rainmeter/releases/download/v4.5.28.3936/Rainmeter-4.5.28.exe",installer);
    using(var hash=System.Security.Cryptography.SHA256.Create())
    using(var input=File.OpenRead(installer)){
     var actual=BitConverter.ToString(hash.ComputeHash(input)).Replace("-","");
     if(actual!="DE6E010F8C28882BC28DCD8F319C899F34DFDDEC51E1E4DD4E7A23F68EBFE14D")throw new InvalidDataException("Rainmeter 下载校验失败。");
    }
    using(var process=System.Diagnostics.Process.Start(installer,"/S /PORTABLE=1 /D="+root)){
     process.WaitForExit();
     if(process.ExitCode!=0||!File.Exists(rm))throw new IOException("Rainmeter 安装失败。");
    }
   }finally{File.Delete(installer);}
  }
  Directory.CreateDirectory(Path.GetDirectoryName(skin));
  var config=Path.Combine(root,"Rainmeter.ini");
  if(!File.Exists(config)||!File.ReadAllText(config).Contains("[WordFloat]")){
   var screen=Screen.AllScreens.FirstOrDefault(s=>!s.Primary)??Screen.PrimaryScreen;
   var area=screen.WorkingArea;
   string settings="[Rainmeter]\r\nLanguage=2052\r\n[WordFloat]\r\nActive=1\r\nAlwaysOnTop=-2\r\nDraggable=0\r\nKeepOnScreen=1\r\nSavePosition=0\r\nWindowX="+(area.Right-501)+"@0\r\nWindowY="+(area.Top+27)+"@0\r\n";
   File.WriteAllText(config,settings,Encoding.Unicode);
  }
 }
 [STAThread]static void Main(string[] args){
  bool created;using(var mutex=new Mutex(true,channel,out created)){
   if(!created){
    int rev=0,index=-1;
    if(args.Length==2&&(!int.TryParse(args[0],out rev)||!int.TryParse(args[1],out index)))return;
    if(args.Contains("--quit"))index=-2;
    PostMessage(FindWindow(null,channel),command,(IntPtr)rev,(IntPtr)index);return;
   }
   if(args.Contains("--quit"))return;

   Application.EnableVisualStyles();
   Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
   try{PrepareRainmeter();using(var engine=new FloatCard())Application.Run();}
   catch(OperationCanceledException){return;}
   catch(Exception e){MessageBox.Show(e.Message,"浮词");}
  }
 }
 
}





