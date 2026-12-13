using System;
using System.Reflection;
using System.Runtime.Serialization;
using Oxp3AutoBypass;
class IdleTest {
 static object Obj(Type t){var o=FormatterServices.GetUninitializedObject(t);GC.SuppressFinalize(o);return o;}
 static object f=Obj(typeof(MainForm));
 const BindingFlags flags=BindingFlags.Instance | BindingFlags.NonPublic;
 static void Set(string k,object v){typeof(MainForm).GetField(k,flags).SetValue(f,v);}
 static object Call(string k){return typeof(MainForm).GetMethod(k,flags).Invoke(f,null);}
 static void Check(bool b){if(!b)throw new Exception("activity regression");}
 static int Main(){
  var p=new ChargePolicy(); Set("policy",p);
  Check(!(bool)Call("NeedsPoll"));
  Set("hardware",Obj(typeof(WindowsHardware)));
  Check(!(bool)Call("NeedsPoll"));
  Set("startupWaitActive",true);
  Check((bool)Call("NeedsPoll"));
  Set("startupWaitActive",false);
  Set("resumePending",true);Call("Poll");
  Check(!(bool)Call("NeedsPoll"));
  string reason;var s=new ChargeSample(true,AcState.Connected,95,0,95,DateTime.UtcNow);
  Check(p.TryArm(s,out reason));Check((bool)Call("NeedsPoll"));
  p.Stop(s);Check(!(bool)Call("NeedsPoll"));
  Set("suspendPending",true); Call("Poll");Check(!(bool)Call("NeedsPoll"));
  Set("resumeWanted",true);Check((bool)Call("NeedsPoll"));
  Console.WriteLine("Idle and power gate checks passed");return 0;
 }
}
