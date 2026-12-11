using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
static class Program {
 [STAThread]static void Main(){bool first;using(var mutex=new Mutex(true,"Local\\QuickTranslate-8C0C83D7",out first)){if(!first)return;ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Tray());}}
 public static Icon AppIcon(){return Icon.ExtractAssociatedIcon(Application.ExecutablePath);}
}
sealed class HotKeyWindow:NativeWindow,IDisposable {
 [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 public event Action Trigger;
 int active;uint modifiers,key;bool configured;
 public HotKeyWindow(){CreateHandle(new CreateParams());}
 public void Apply(uint nextModifiers,uint nextKey,Action commit){
  Shortcut.Validate(nextModifiers,nextKey);
  if(active!=0&&configured&&modifiers==nextModifiers&&key==nextKey){commit();return;}
  int next=active==1?2:1;
  if(!RegisterHotKey(Handle,next,nextModifiers|0x4000,nextKey))throw new ServiceError(Shortcut.Text(nextModifiers,nextKey)+" 已被占用或被系统保留，请选择其他组合。原设置未更改。");
  try{commit();}catch{UnregisterHotKey(Handle,next);throw;}
  if(active!=0)UnregisterHotKey(Handle,active);active=next;modifiers=nextModifiers;key=nextKey;configured=true;
 }
 public void Pause(){if(active!=0){UnregisterHotKey(Handle,active);active=0;}}
 public void Resume(){if(active==0&&configured)Apply(modifiers,key,delegate{});}
 protected override void WndProc(ref Message m){if(m.Msg==0x0312&&active!=0&&m.WParam.ToInt32()==active&&Trigger!=null)Trigger();base.WndProc(ref m);}
 public void Dispose(){Pause();DestroyHandle();}
}
sealed class Tray:ApplicationContext {
 readonly string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"QuickTranslate","settings.dat");
 Settings settings;NotifyIcon icon;HotKeyWindow hotkey;Popup popup;SettingsWindow editor;CancellationTokenSource running;HttpClient client;int generation,engine=1;bool capturing,exiting;string selectedText;
 public Tray(){
  try{settings=Settings.Load(config)??new Settings();}catch{settings=new Settings();}
  try{Shortcut.Validate(settings.HotkeyModifiers,settings.HotkeyKey);}catch{settings.HotkeyModifiers=2;settings.HotkeyKey=84;}
  client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=Timeout.InfiniteTimeSpan,MaxResponseContentBufferSize=2097152};
  var menu=new ContextMenuStrip();menu.Items.Add("设置",null,delegate{OpenSettings();});menu.Items.Add("退出",null,delegate{Exit();});
  icon=new NotifyIcon{Text="复制后翻译 · "+Shortcut.Text(settings.HotkeyModifiers,settings.HotkeyKey),Icon=Program.AppIcon(),Visible=true,ContextMenuStrip=menu};icon.MouseClick+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Left)menu.Show(Cursor.Position);};
  hotkey=new HotKeyWindow();hotkey.Trigger+=async delegate{await TranslateSelection();};
  try{hotkey.Apply(settings.HotkeyModifiers,settings.HotkeyKey,delegate{});}catch(Exception e){MessageBox.Show(e.Message+"\r\n请点击托盘图标打开设置修改快捷键。","选词翻译",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
 }
 void ApplySettings(Settings next){hotkey.Apply(next.HotkeyModifiers,next.HotkeyKey,delegate{SettingsWindow.Persist(next,config);});}
 void RecordShortcut(bool capture){if(capture)hotkey.Pause();else hotkey.Resume();}
 void OpenSettings(){if(editor!=null && !editor.IsDisposed){editor.Activate();return;}editor=new SettingsWindow(settings,client,ApplySettings,RecordShortcut);editor.FormClosed+=delegate{if(editor.DialogResult==DialogResult.OK){settings=editor.Result;icon.Text="复制后翻译 · "+Shortcut.Text(settings.HotkeyModifiers,settings.HotkeyKey);generation++;if(running!=null)running.Cancel();if(popup!=null && !popup.IsDisposed)popup.Set("设置已保存，请先 Ctrl+C 复制，再按 "+Shortcut.Text(settings.HotkeyModifiers,settings.HotkeyKey)+" 翻译，或切换引擎重新翻译当前文本。",false);}};editor.Show();}
 Popup GetPopup(Point point){if(popup==null || popup.IsDisposed){popup=new Popup(engine);popup.EngineChanged+=async delegate(int value){engine=value;if(!String.IsNullOrWhiteSpace(selectedText)&&!exiting)await TranslateCurrent();};popup.FormClosed+=delegate{generation++;selectedText=null;if(running!=null)running.Cancel();};popup.Place(point);}return popup;}
 async Task TranslateSelection(){
  if(exiting || capturing || (editor!=null && !editor.IsDisposed && editor.ContainsFocus))return;
  int id=++generation;if(running!=null)running.Cancel();selectedText=null;
  Point point=Cursor.Position;
  try{
   settings.Validate();capturing=true;string text;try{text=await ClipboardText.Read();}finally{capturing=false;}
   if(id!=generation || exiting)return;selectedText=text;GetPopup(point);await TranslateCurrent();
  }catch(OperationCanceledException){}catch(Exception e){if(id==generation && !exiting)GetPopup(point).Set(e.Message,true);}
 }
 async Task TranslateCurrent(){
  if(exiting || popup==null || popup.IsDisposed)return;
  int id=++generation;if(running!=null)running.Cancel();var request=new CancellationTokenSource();running=request;var box=popup;
  string text=selectedText;int chosen=engine;
  box.Set("正在使用"+Engines.Name(chosen)+"翻译…",false);
  try{string result=await Translation.Run(settings.Clone(),text,chosen,client,request.Token);if(id==generation && !exiting && !box.IsDisposed)box.Set(result,false);}
  catch(OperationCanceledException){}catch(Exception e){if(id==generation && !exiting && !box.IsDisposed)box.Set(e.Message,true);}
  finally{if(running==request)running=null;request.Dispose();}
 }
 void Exit(){exiting=true;generation++;if(running!=null)running.Cancel();if(editor!=null)editor.Close();if(popup!=null)popup.Close();if(hotkey!=null)hotkey.Dispose();icon.Visible=false;icon.Dispose();client.Dispose();ExitThread();}
}
sealed class Popup:Form {
 readonly TextBox text=new TextBox{Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,BackColor=Color.White,WordWrap=true};
 readonly ToolStripDropDownButton selector=new ToolStripDropDownButton();
 public event Action<int> EngineChanged;
 public int Engine {get;private set;}
 protected override bool ShowWithoutActivation{get{return true;}}
 public Popup(int engine){SuspendLayout();Text="选词翻译";Icon=Program.AppIcon();Font=new Font("Microsoft YaHei UI",10);AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;ClientSize=new Size(460,290);MinimumSize=new Size(300,200);Padding=new Padding(14);ShowInTaskbar=false;TopMost=true;MaximizeBox=false;MinimizeBox=false;
  var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,40));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  var tools=new ToolStrip{Dock=DockStyle.Fill,GripStyle=ToolStripGripStyle.Hidden,BackColor=Color.White,Font=Font,AutoSize=false};tools.Items.Add(new ToolStripLabel("翻译引擎"));tools.Items.Add(selector);
  foreach(int value in Engines.All){int itemEngine=value;var item=new ToolStripMenuItem(Engines.Name(value)){Tag=value};item.Click+=delegate{if(Engine==itemEngine)return;SetEngine(itemEngine);var changed=EngineChanged;if(changed!=null)changed(itemEngine);};selector.DropDownItems.Add(item);}SetEngine(engine);
  layout.Controls.Add(tools,0,0);layout.Controls.Add(text,0,1);Controls.Add(layout);ResumeLayout(true);
 }
 void SetEngine(int value){Engine=value;selector.Text=Engines.Name(value);foreach(ToolStripMenuItem item in selector.DropDownItems)item.Checked=(int)item.Tag==value;}
 Point anchor;
 protected override void OnShown(EventArgs e){base.OnShown(e);Place(anchor);}
 public void Place(Point point){anchor=point;StartPosition=FormStartPosition.Manual;var area=Screen.FromPoint(point).WorkingArea;Location=new Point(Math.Max(area.Left,Math.Min(point.X+16,area.Right-Width)),Math.Max(area.Top,Math.Min(point.Y+20,area.Bottom-Height)));}
 public void Set(string value,bool error){text.ForeColor=error?Color.Firebrick:Color.FromArgb(35,45,55);text.Text=value;text.SelectionStart=0;text.SelectionLength=0;text.ScrollToCaret();if(!Visible)Show();}
}
sealed class SettingsWindow:Form {
 public Settings Result;readonly Settings draft;readonly Action<Settings> apply;readonly Action<bool> recording;readonly HttpClient client;
 readonly TextBox key=new TextBox{Dock=DockStyle.Fill,UseSystemPasswordChar=true};readonly CheckBox startup=new CheckBox{Text="开机自动启动",AutoSize=true};
 readonly Button balance=new Button{Text="查询字符余额",Size=new Size(150,34)};
 readonly RichTextBox status=new RichTextBox{ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=RichTextBoxScrollBars.Vertical,BorderStyle=BorderStyle.None,BackColor=SystemColors.Control,DetectUrls=false,Text="点击查询，分别显示四个引擎的剩余字符数。"};
 readonly TextBox hotkeyBox=new TextBox{Dock=DockStyle.Fill,ReadOnly=true,ShortcutsEnabled=false};
 readonly Label hotkeyHint=new Label{Dock=DockStyle.Fill,Text="点击上方输入框后按组合键；保存后生效。"};
 uint hotkeyModifiers,hotkeyKey;
 CancellationTokenSource querying;
 const string runPath="Software\\Microsoft\\Windows\\CurrentVersion\\Run";
 public SettingsWindow(Settings settings,HttpClient http,Action<Settings> saveSettings,Action<bool> captureShortcut){draft=settings.Clone();apply=saveSettings;recording=captureShortcut;client=http;hotkeyModifiers=draft.HotkeyModifiers;hotkeyKey=draft.HotkeyKey;SuspendLayout();Text="选词翻译 · 设置";Icon=Program.AppIcon();Font=new Font("Microsoft YaHei UI",10);AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;ClientSize=new Size(720,550);MinimumSize=new Size(660,520);StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;
  var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(20),ColumnCount=1,RowCount=10};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foreach(int h in new[]{30,38,30,30,38,44,40,44})layout.RowStyles.Add(new RowStyle(SizeType.Absolute,h));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,44));
  layout.Controls.Add(new Label{Text="灵动翻译 API 密钥",AutoSize=true},0,0);key.Text=draft.Key??"";layout.Controls.Add(key,0,1);layout.Controls.Add(new Label{Text="密钥仅在当前 Windows 用户下加密保存。",AutoSize=true},0,2);layout.Controls.Add(new Label{Text="翻译快捷键（点击后直接按键录入）",AutoSize=true},0,3);hotkeyBox.Text=Shortcut.Text(hotkeyModifiers,hotkeyKey);layout.Controls.Add(hotkeyBox,0,4);layout.Controls.Add(hotkeyHint,0,5);layout.Controls.Add(startup,0,6);layout.Controls.Add(balance,0,7);layout.Controls.Add(status,0,8);
  hotkeyBox.Enter+=delegate{ChangeRecording(true);};hotkeyBox.Leave+=delegate{ChangeRecording(false);};hotkeyBox.KeyDown+=RecordKey;Deactivate+=delegate{ChangeRecording(false);};Activated+=delegate{if(hotkeyBox.ContainsFocus)ChangeRecording(true);};
  var save=new Button{Text="保存",Size=new Size(110,34),Anchor=AnchorStyles.Right};save.Click+=delegate{Save();};layout.Controls.Add(save,0,9);Controls.Add(layout);AcceptButton=save;
  balance.Click+=async delegate{await QueryBalance();};key.TextChanged+=delegate{if(querying!=null)querying.Cancel();status.Text="密钥已修改，请重新查询余额。";status.ForeColor=SystemColors.ControlText;};
  FormClosing+=delegate{if(querying!=null)querying.Cancel();ChangeRecording(false);};
  using(var reg=Registry.CurrentUser.OpenSubKey(runPath)){startup.Checked=reg!=null && reg.GetValue("QuickTranslate")!=null;}ResumeLayout(true);
 }
 async Task QueryBalance(){
  if(querying!=null)return;var snapshot=new Settings{Key=key.Text.Trim()};try{snapshot.Validate();}catch(Exception e){status.ForeColor=Color.Firebrick;status.Text=e.Message;return;}
  var request=new CancellationTokenSource();querying=request;balance.Enabled=false;status.ForeColor=SystemColors.ControlText;status.Text="正在查询四个引擎的字符余额…";
  try{var tasks=Engines.All.Select(async engine=>{try{long n=await Translation.Balance(snapshot,engine,client,request.Token);return new BalanceLine{Text=Engines.Name(engine)+"："+n.ToString("N0")+" 字符"};}catch(OperationCanceledException){throw;}catch(Exception e){return new BalanceLine{Text=Engines.Name(engine)+"："+e.Message,Error=true};}}).ToArray();var lines=await Task.WhenAll(tasks);request.Token.ThrowIfCancellationRequested();if(!IsDisposed){status.Clear();foreach(var line in lines){status.SelectionStart=status.TextLength;status.SelectionColor=line.Error?Color.Firebrick:SystemColors.ControlText;status.AppendText(line.Text+"\r\n");}status.SelectionStart=0;status.SelectionLength=0;status.ScrollToCaret();}}
  catch(OperationCanceledException){}finally{if(querying==request)querying=null;request.Dispose();if(!IsDisposed)balance.Enabled=true;}
 }
 sealed class BalanceLine {public string Text;public bool Error;}
 void ChangeRecording(bool capture){try{recording(capture);}catch(Exception e){hotkeyHint.ForeColor=Color.Firebrick;hotkeyHint.Text=e.Message;}}
 void RecordKey(object sender,KeyEventArgs e){
  if(e.KeyCode==Keys.Tab)return;
  e.SuppressKeyPress=true;e.Handled=true;
  if(e.KeyCode==Keys.ControlKey||e.KeyCode==Keys.ShiftKey||e.KeyCode==Keys.Menu||e.KeyCode==Keys.LControlKey||e.KeyCode==Keys.RControlKey||e.KeyCode==Keys.LShiftKey||e.KeyCode==Keys.RShiftKey||e.KeyCode==Keys.LMenu||e.KeyCode==Keys.RMenu)return;
  uint modifiers=(e.Control?2u:0u)|(e.Alt?1u:0u)|(e.Shift?4u:0u),keyCode=(uint)e.KeyCode;
  try{Shortcut.Validate(modifiers,keyCode);hotkeyModifiers=modifiers;hotkeyKey=keyCode;hotkeyBox.Text=Shortcut.Text(modifiers,keyCode);hotkeyHint.ForeColor=SystemColors.ControlText;hotkeyHint.Text="保存后立即生效；若被占用，将保留原快捷键。";}
  catch(Exception ex){hotkeyHint.ForeColor=Color.Firebrick;hotkeyHint.Text=ex.Message;}
 }
 public static void Persist(Settings next,string path){
  next.Validate();object previous;using(var reg=Registry.CurrentUser.CreateSubKey(runPath)){previous=reg.GetValue("QuickTranslate");try{if(next.Startup)reg.SetValue("QuickTranslate","\""+Application.ExecutablePath+"\"");else reg.DeleteValue("QuickTranslate",false);next.Save(path);}catch{if(previous==null)reg.DeleteValue("QuickTranslate",false);else reg.SetValue("QuickTranslate",previous);throw;}}
 }
 void Save(){try{var next=new Settings{Key=key.Text.Trim(),Startup=startup.Checked,HotkeyModifiers=hotkeyModifiers,HotkeyKey=hotkeyKey};next.Validate();apply(next);Result=next;DialogResult=DialogResult.OK;Close();}catch(Exception e){MessageBox.Show(e.Message,"无法保存设置",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
}

