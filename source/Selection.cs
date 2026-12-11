using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
public static class ClipboardText {
 // Called only from the registered hotkey on the STA UI thread. Never write clipboard.
 public static async Task<string> Read(Func<string> read=null){
  if(read==null)read=()=>Clipboard.GetText(TextDataFormat.UnicodeText);
  for(int attempt=0;attempt<8;attempt++){
   try{string text=read();if(String.IsNullOrWhiteSpace(text))throw new ServiceError("剪贴板中没有可翻译的文字。请先选中英文并按 Ctrl+C，再按翻译快捷键。");return text;}
   catch(ExternalException){if(attempt==7)throw new ServiceError("剪贴板正忙，请稍后重新按翻译快捷键。");}
   await Task.Delay(50);
  }
  throw new ServiceError("无法读取剪贴板文字，请重新复制后重试。");
 }
}

