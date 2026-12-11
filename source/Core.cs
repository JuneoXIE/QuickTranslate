using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

public sealed class Settings {
 public string Key {get;set;}
 public bool Startup {get;set;}
 public uint HotkeyModifiers {get;set;}
 public uint HotkeyKey {get;set;}
 public Settings(){HotkeyModifiers=2;HotkeyKey=84;}
 public void Validate(){Shortcut.Validate(HotkeyModifiers,HotkeyKey);if(String.IsNullOrWhiteSpace(Key))throw new ServiceError("请先在设置中填写灵动翻译 API 密钥。");if(Key.Any(char.IsWhiteSpace)||Key.Any(char.IsControl))throw new ServiceError("密钥不能包含空格、换行等字符，请只填写密钥本身。");}
 public Settings Clone(){return new Settings{Key=Key,Startup=Startup,HotkeyModifiers=HotkeyModifiers,HotkeyKey=HotkeyKey};}
 public static Settings Load(string path){return File.Exists(path)?Json.Decode<Settings>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser))):new Settings();}
 public void Save(string path){Validate();Directory.CreateDirectory(Path.GetDirectoryName(path));byte[] data=ProtectedData.Protect(Encoding.UTF8.GetBytes(Json.Encode(this)),null,DataProtectionScope.CurrentUser);string temp=path+".tmp";try{File.WriteAllBytes(temp,data);if(File.Exists(path))File.Replace(temp,path,null,true);else File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}}
}
public static class Json {
 public static string Encode(object o){return new JavaScriptSerializer().Serialize(o);}
 public static T Decode<T>(string s){return new JavaScriptSerializer{MaxJsonLength=2097152}.Deserialize<T>(s);}
}
public sealed class ServiceError:Exception {public ServiceError(string message):base(message){}}
public static class Engines {
 public static readonly int[] All={1,2,4,3};
 public static string Name(int id){switch(id){case 1:return "DeepL";case 2:return "谷歌";case 3:return "百度";case 4:return "有道";default:throw new ServiceError("不支持的翻译引擎。");}}
 public static string Target(int id){switch(id){case 1:return "ZH";case 2:return "zh-cn";case 3:return "zh";case 4:return "zh-CHS";default:throw new ServiceError("不支持的翻译引擎。");}}
}
public static class Translation {
 const string Base="https://ldfy.cc/translation/language/";
 public static HttpRequestMessage Request(string key,int engine,string text){
  Engines.Name(engine);var r=new HttpRequestMessage(text==null?HttpMethod.Get:HttpMethod.Post,Base+(text==null?"balance?engineId="+engine:"translate"));
  r.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
  if(text!=null)r.Content=new StringContent(Json.Encode(new{text=text,sourceLang=engine==1?"EN":"en",targetLang=Engines.Target(engine),type=engine.ToString(CultureInfo.InvariantCulture)}),Encoding.UTF8,"application/json");
  return r;
 }
 static ServiceError Status(int code){return new ServiceError(code==401||code==403?"灵动翻译密钥验证失败，请检查密钥。":code==402?"当前引擎字符余额不足，请查询余额或切换引擎。":code==429?"请求过于频繁，请稍后重试。":"灵动翻译服务返回错误（状态码 "+code+"）。");}
 static Dictionary<string,object> Data(string json){
  try{var root=(Dictionary<string,object>)new JavaScriptSerializer{MaxJsonLength=2097152}.DeserializeObject(json);int code=Convert.ToInt32(root["code"],CultureInfo.InvariantCulture);if(code!=200)throw Status(code);return (Dictionary<string,object>)root["data"];}
  catch(ServiceError){throw;}catch{throw new ServiceError("灵动翻译响应格式异常，请稍后重试。");}
 }
 public static string ParseTranslation(string json){try{string value=(string)Data(json)["translatedText"];if(String.IsNullOrWhiteSpace(value))throw new FormatException();return value;}catch(ServiceError){throw;}catch{throw new ServiceError("灵动翻译未返回有效译文。");}}
 public static long ParseBalance(string json){try{long n;if(!Int64.TryParse(Convert.ToString(Data(json)["balance"],CultureInfo.InvariantCulture),NumberStyles.None,CultureInfo.InvariantCulture,out n))throw new FormatException();return n;}catch(ServiceError){throw;}catch{throw new ServiceError("灵动翻译未返回有效字符余额。");}}
 static async Task<string> Send(Settings settings,int engine,string text,HttpClient client,CancellationToken cancel){
  settings.Validate();cancel.ThrowIfCancellationRequested();using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel)){timeout.CancelAfter(15000);
   try{using(var r=Request(settings.Key,engine,text))using(var response=await client.SendAsync(r,HttpCompletionOption.ResponseContentRead,timeout.Token)){
    if(!response.IsSuccessStatusCode)throw Status((int)response.StatusCode);
    return await response.Content.ReadAsStringAsync();
   }}catch(ServiceError){throw;}catch(OperationCanceledException){cancel.ThrowIfCancellationRequested();throw new ServiceError("请求超时（15秒），请稍后重试。");}catch(HttpRequestException){throw new ServiceError("网络连接失败，请检查网络及系统代理。");}catch{throw new ServiceError("灵动翻译请求未成功，请检查配置或稍后重试。");}
  }
 }
 public static async Task<string> Run(Settings settings,string text,int engine,HttpClient client,CancellationToken cancel){if(String.IsNullOrWhiteSpace(text))throw new ServiceError("没有获取到选中文字。");if(text.Length>10000)throw new ServiceError("选中文字超过 10000 字符，请分段选择后翻译。");return ParseTranslation(await Send(settings,engine,text,client,cancel));}
 public static async Task<long> Balance(Settings settings,int engine,HttpClient client,CancellationToken cancel){return ParseBalance(await Send(settings,engine,null,client,cancel));}
}

public static class Shortcut {
 public static void Validate(uint modifiers,uint key){if((modifiers&3)==0 || (modifiers&~7u)!=0 || !((key>=65&&key<=90)||(key>=48&&key<=57)||(key>=112&&key<=123)))throw new ServiceError("请使用 Ctrl/Alt（可加 Shift）搭配字母、数字或 F1–F12。");}
 public static string Text(uint modifiers,uint key){Validate(modifiers,key);return ((modifiers&2)!=0?"Ctrl+":"")+((modifiers&1)!=0?"Alt+":"")+((modifiers&4)!=0?"Shift+":"")+(key>=112?"F"+(key-111):((char)key).ToString());}
 public static int[] ReleaseKeys(uint key){return new[]{16,17,18,(int)key};}
}
