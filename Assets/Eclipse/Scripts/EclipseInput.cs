using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Eclipse
{
    public enum EclipseAction { Left,Right,Up,Down,Jump,Dash,Sprint,Slide,Grapple,Attack,Heavy,Skill,Bind,Interact,Lantern,Pause,Respawn,PreviousWeapon,NextWeapon,EquipLantern,CharacterSkill,EquipKnife,EquipStar,EquipAxe,EquipBow,EquipScythe,Map }
    public static class EclipseInput
    {
        static readonly Key[] Defaults={Key.A,Key.D,Key.W,Key.S,Key.Space,Key.LeftShift,Key.C,Key.LeftCtrl,Key.G,Key.J,Key.K,Key.L,Key.Q,Key.E,Key.F,Key.Escape,Key.R,Key.Z,Key.X,Key.Digit6,Key.T,Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4,Key.Digit5,Key.M};
        static readonly string[] PadDefaults={"","","","","buttonSouth","buttonEast","leftShoulder","leftTrigger","rightTrigger","buttonWest","buttonNorth","rightShoulder","dpad/down","rightStickPress","select","start","leftStickPress","dpad/left","dpad/right","dpad/up","","","","","","",""};
        static readonly Key[] keys=new Key[Defaults.Length];
        static readonly string[] padPaths=new string[Defaults.Length];
        static EclipseInput()
        {
            for(int i=0;i<keys.Length;i++){keys[i]=(Key)PlayerPrefs.GetInt("Eclipse.Key."+i,(int)Defaults[i]);if(!Enum.IsDefined(typeof(Key),keys[i]))keys[i]=Defaults[i];padPaths[i]=PlayerPrefs.GetString("Eclipse.Pad."+i,PadDefaults[i]);}
        }
        static ButtonControl KeyButton(EclipseAction a)
        {
            var k=Keyboard.current;
            if(k==null||keys[(int)a]==Key.None)return null;
            return k[keys[(int)a]];
        }
        static ButtonControl PadButton(EclipseAction a)
        {
            var g=Gamepad.current;string path=padPaths[(int)a];
            return PadPath(g,path);
        }
        static ButtonControl PadPath(Gamepad g,string path)
        {
            if(g==null)return null;
            switch(path)
            {
                case "buttonSouth":return g.buttonSouth;
                case "buttonEast":return g.buttonEast;
                case "buttonWest":return g.buttonWest;
                case "buttonNorth":return g.buttonNorth;
                case "leftShoulder":return g.leftShoulder;
                case "rightShoulder":return g.rightShoulder;
                case "leftTrigger":return g.leftTrigger;
                case "rightTrigger":return g.rightTrigger;
                case "leftStickPress":return g.leftStickButton;
                case "rightStickPress":return g.rightStickButton;
                case "dpad/up":return g.dpad.up;
                case "dpad/down":return g.dpad.down;
                case "dpad/left":return g.dpad.left;
                case "dpad/right":return g.dpad.right;
                case "start":return g.startButton;
                case "select":return g.selectButton;
                default:return null;
            }
        }
        static bool State(ButtonControl b,bool pressed)=>b!=null&&(pressed?b.wasPressedThisFrame:b.isPressed);
        static bool Read(EclipseAction a,bool pressed)
        {
            if(State(KeyButton(a),pressed)||State(PadButton(a),pressed))return true;
            var k=Keyboard.current;
            if(k!=null)
            {
                if(a==EclipseAction.Left&&keys[(int)a]==Key.A&&Array.IndexOf(keys,Key.LeftArrow)<0&&State(k.leftArrowKey,pressed))return true;
                if(a==EclipseAction.Right&&keys[(int)a]==Key.D&&Array.IndexOf(keys,Key.RightArrow)<0&&State(k.rightArrowKey,pressed))return true;
                if(a==EclipseAction.Up&&keys[(int)a]==Key.W&&Array.IndexOf(keys,Key.UpArrow)<0&&State(k.upArrowKey,pressed))return true;
                if(a==EclipseAction.Down&&keys[(int)a]==Key.S&&Array.IndexOf(keys,Key.DownArrow)<0&&State(k.downArrowKey,pressed))return true;
                if(a==EclipseAction.Dash&&keys[(int)a]==Key.LeftShift&&Array.IndexOf(keys,Key.RightShift)<0&&State(k.rightShiftKey,pressed))return true;
                if(a==EclipseAction.Map&&keys[(int)a]==Key.M&&Array.IndexOf(keys,Key.Tab)<0&&State(k.tabKey,pressed))return true;
            }
            if(a==EclipseAction.CharacterSkill&&Gamepad.current!=null&&string.IsNullOrEmpty(padPaths[(int)a])){var g=Gamepad.current;return g.leftShoulder.isPressed&&State(g.rightShoulder,pressed);}
            return a==EclipseAction.Attack&&State(Mouse.current?.leftButton,pressed);
        }
        public static bool Shortcut(Key key)
        {
            var k=Keyboard.current;
            return k!=null&&Array.IndexOf(keys,key)<0&&k[key].wasPressedThisFrame;
        }
        public static bool Pressed(EclipseAction a)=>Read(a,true);
        public static bool Held(EclipseAction a)=>Read(a,false);
        public static float Horizontal
        {
            get{float x=(Held(EclipseAction.Right)?1:0)-(Held(EclipseAction.Left)?1:0);var g=Gamepad.current;if(Mathf.Abs(x)<.1f&&g!=null){float v=g.leftStick.x.ReadValue();if(Mathf.Abs(v)>.24f)x=v;}return x;}
        }
        public static float Vertical
        {
            get{float y=(Held(EclipseAction.Up)?1:0)-(Held(EclipseAction.Down)?1:0);var g=Gamepad.current;if(Mathf.Abs(y)<.1f&&g!=null){float v=g.leftStick.y.ReadValue();if(Mathf.Abs(v)>.35f)y=v;}return y;}
        }
        public static string KeyLabel(EclipseAction a)
        {string key=keys[(int)a].ToString();return key.StartsWith("Digit")?key.Substring(5):key.Replace("Left","L ").Replace("Right","R ");}
        public static string ActionLabel(EclipseAction a)
        {
            switch(a){case EclipseAction.Heavy:return "HEAVY ATTACK";case EclipseAction.Skill:return "WEAPON SKILL";case EclipseAction.CharacterSkill:return "HERO SKILL";case EclipseAction.PreviousWeapon:return "PREV WEAPON";case EclipseAction.NextWeapon:return "NEXT WEAPON";case EclipseAction.EquipLantern:return "EQUIP LANTERN";case EclipseAction.EquipKnife:return "EQUIP KNIFE";case EclipseAction.EquipStar:return "EQUIP STAR";case EclipseAction.EquipAxe:return "EQUIP AXE";case EclipseAction.EquipBow:return "EQUIP BOW";case EclipseAction.EquipScythe:return "EQUIP SCYTHE";default:return a.ToString().ToUpperInvariant();}
        }
        public static string PadLabel(EclipseAction a)
        {
            string path=padPaths[(int)a];
            switch(path){case "buttonSouth":return "A / Cross";case "buttonEast":return "B / Circle";case "buttonWest":return "X / Square";case "buttonNorth":return "Y / Triangle";case "leftShoulder":return "LB";case "rightShoulder":return "RB";case "leftTrigger":return "LT";case "rightTrigger":return "RT";case "leftStickPress":return "L3";case "rightStickPress":return "R3";case "start":return "Start";case "select":return "Select";case "":return a==EclipseAction.CharacterSkill?"LB + RB":(int)a<4?"Left stick":"Unbound";default:return path.Replace("dpad/","D-pad ");}
        }
        public static bool Capture(EclipseAction action,bool gamepad)
        {
            int i=(int)action;
            if(gamepad)
            {
                var g=Gamepad.current;if(g==null)return false;
                string[] candidates={"buttonSouth","buttonEast","buttonWest","buttonNorth","leftShoulder","rightShoulder","leftTrigger","rightTrigger","leftStickPress","rightStickPress","dpad/up","dpad/down","dpad/left","dpad/right","start","select"};
                foreach(string path in candidates)
                {
                    if(!State(PadPath(g,path),true))continue;
                    int old=Array.IndexOf(padPaths,path);if(old>=0&&old!=i){padPaths[old]=padPaths[i];PlayerPrefs.SetString("Eclipse.Pad."+old,padPaths[old]);}
                    padPaths[i]=path;PlayerPrefs.SetString("Eclipse.Pad."+i,path);PlayerPrefs.Save();return true;
                }
            }
            else
            {
                var k=Keyboard.current;if(k==null)return false;
                foreach(var key in k.allKeys)
                {
                    if(!key.wasPressedThisFrame||key.keyCode==Key.None||key.keyCode==Key.Escape&&action!=EclipseAction.Pause)continue;
                    int old=Array.IndexOf(keys,key.keyCode);if(old>=0&&old!=i){keys[old]=keys[i];PlayerPrefs.SetInt("Eclipse.Key."+old,(int)keys[old]);}
                    keys[i]=key.keyCode;PlayerPrefs.SetInt("Eclipse.Key."+i,(int)keys[i]);PlayerPrefs.Save();return true;
                }
            }
            return false;
        }
        public static void Reset(){for(int i=0;i<keys.Length;i++){keys[i]=Defaults[i];padPaths[i]=PadDefaults[i];PlayerPrefs.DeleteKey("Eclipse.Key."+i);PlayerPrefs.DeleteKey("Eclipse.Pad."+i);}PlayerPrefs.Save();}
    }
}
