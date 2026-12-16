using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
namespace Oxp3AutoBypass{
    internal sealed partial class MainForm {
        static Color Mint {get{return Color.FromArgb(64,225,186);}}
        static Color Strip {get{return Dark?Color.FromArgb(17,42,45):Color.FromArgb(20,44,58);}}
        static Color Soft {get{return Dark?Color.FromArgb(34,40,49):Color.FromArgb(243,246,249);}}
        static void Round(Graphics g,RectangleF r,float radius,Color fill,Color border){
            if(r.Width<2 || r.Height<2)return;
            float d=Math.Min(Math.Min(r.Width,r.Height),2*radius);
            using(var curve=new GraphicsPath()){
                curve.AddArc(r.X,r.Y,d,d,180,90);curve.AddArc(r.Right-d,r.Y,d,d,270,90);
                curve.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);curve.AddArc(r.X,r.Bottom-d,d,d,90,90);curve.CloseFigure();
                using(var brush=new SolidBrush(fill))g.FillPath(brush,curve);
                if(border.A>0)using(var pen=new Pen(border))g.DrawPath(pen,curve);
            }
        }
        static void Print(Graphics g,string value,RectangleF r,float size,Color fg,bool bold=false,bool center=false){
            if(r.Width<2 || r.Height<2 || String.IsNullOrEmpty(value))return;
            using(var f=new Font(Environment.OSVersion.Platform==PlatformID.Win32NT?"Segoe UI":"Noto Sans CJK KR",Math.Max(6,size),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var pen=new SolidBrush(fg))
            using(var fmt=new StringFormat{Alignment=center?StringAlignment.Center:StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
                g.DrawString(value,f,pen,r,fmt);
        }
        // Icons are drawn only when an existing control is invalidated.
        static void Glyph(Graphics g,string kind,float x,float y,float size,Color fg){
            var state=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(size/24,size/24);
            using(var p=new Pen(fg,1.85f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round})
            using(var b=new SolidBrush(fg)){
                if(kind=="bolt")g.FillPolygon(b,new PointF[]{new PointF(14,1),new PointF(3,14),new PointF(11,14),new PointF(9,23),new PointF(21,9),new PointF(13,9)});
            }
            g.Restore(state);
        }
        static void Face(Graphics g,Rectangle r,string label,Color bg,Color fg,Color line,float u,bool filled){
            if(r.Width<4 || r.Height<4)return;
            var state=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
            Round(g,new RectangleF(r.X+1,r.Y+1,r.Width-2,r.Height-2),9*u,bg,line);
            var a=label.Replace("\r","").Split('\n');
            for(int k=0;k<a.Length;k++){
                float band=Math.Min(r.Height/a.Length,23*u);
                var area=new RectangleF(r.X+3,r.Y+(r.Height-band*a.Length)*.5f+band*k,r.Width-6,band);
                float size=Math.Min((a.Length>1?12:13.5f)*u,area.Height*.68f);
                if(a[k].Length>1)size=Math.Min(size,(area.Width-3)/Math.Max(1,a[k].Length*(AppLang.Index==0 || AppLang.Index==2 || AppLang.Index==3?.88f:.59f)));
                Print(g,a[k],area,size,fg,filled || k==1,true);
            }
            g.Restore(state);
        }
        static string LoginTitle(){return L("로그인 자동 시작|Start at sign-in|ログイン時に起動|登录时启动|Inicio automático|Início automático|Autostart|Démarrage auto");}
        internal static string LoginState(bool pref,bool? actual,bool saving){
            if(saving)return L("변경 중|Saving|変更中|保存中|Guardando|Salvando|Speichern|En cours");
            if(actual!=pref)return L("확인 필요|Check|要確認|需确认|Revisar|Verificar|Prüfen|À vérifier");
            return pref?L("켜짐|ON|オン|已开启|Activado|Ativado|Ein|Activé"):L("꺼짐|OFF|オフ|已关闭|Desactivado|Desativado|Aus|Désactivé");
        }
        internal static void PaintSwitch(Graphics g,Rectangle r,bool pref,bool? actual,bool saving,bool enabled,float scale){
            bool warn=actual!=pref || saving;
            bool on=pref && !warn;
            Color accent=warn?(Dark?Color.FromArgb(255,199,100):Color.FromArgb(146,76,0)):on?Blue:Muted;
            float w=r.Width,h=r.Height,u=Math.Min(scale,Math.Min(w/158f,h/46f));
            if(u<=0)return;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            Round(g,new RectangleF(1,1,w-2,h-2),9*u,on?Tint:Surface,on||warn?accent:Edge);
            float sw=48*u,sh=26*u,x=w-sw-10*u,y=(h-sh)/2;
            Round(g,new RectangleF(x,y,sw,sh),sh/2,on?ActionFill:warn?accent:Color.FromArgb(99,112,129),Color.Transparent);
            float d=sh-6*u;
            using(var b=new SolidBrush(warn && Dark?Canvas:Color.White))
                g.FillEllipse(b,x+3*u+(warn?.5f:on?1f:0f)*(sw-sh),y+3*u,d,d);
            float end=x-13*u;
            string title=LoginTitle();
            Print(g,title,new RectangleF(10*u,h/2-21*u,end,19*u),Math.Min(12*u,end/(title.Length*(AppLang.Index==0||AppLang.Index==2?.94f:.57f))),Ink,true);
            string state=LoginState(pref,actual,saving);
            Print(g,state,new RectangleF(10*u,h/2-2*u,end,23*u),Math.Min(16*u,end/Math.Max(1,state.Length*(AppLang.Index==0?.98f:.63f))),accent,true);
            if(!enabled && !saving){
                float a=x-18*u,b=h/2+8*u;
                using(var p=new Pen(Muted,1.5f*u)){
                    g.DrawArc(p,a+2*u,b-6*u,6*u,9*u,180,180);g.DrawRectangle(p,a,b-2*u,10*u,8*u);
                }
            }
        }
        sealed class LoginSwitch:Button{
            bool pref,saving;bool? actual;
            internal LoginSwitch(){DoubleBuffered=true;UseMnemonic=false;AccessibleRole=AccessibleRole.CheckButton;}
            internal void Sync(bool p,bool? a,bool s){
                pref=p;actual=a;saving=s;
                string value=LoginTitle()+" · "+LoginState(p,a,s);
                if(Text!=value){Text=value;AccessibleName=value;Invalidate();}
            }
            protected override void OnPaint(PaintEventArgs e){
                e.Graphics.Clear(Parent==null?Canvas:Parent.BackColor);
                PaintSwitch(e.Graphics,ClientRectangle,pref,actual,saving,Enabled,Font.GetHeight(e.Graphics)/17f);
                if(Focused && ShowFocusCues && Width>12 && Height>12)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(5,5,Width-10,Height-10),ForeColor,BackColor);
            }
        }
        sealed class Touch:Button{
            bool over,down;
            internal Touch(){DoubleBuffered=true;UseMnemonic=false;}
            protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
            protected override void OnMouseLeave(EventArgs e){over=down=false;Invalidate();base.OnMouseLeave(e);}
            protected override void OnMouseDown(MouseEventArgs e){down=true;Invalidate();base.OnMouseDown(e);}
            protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
            protected override void OnPaint(PaintEventArgs e){
                e.Graphics.Clear(Parent==null?Canvas:Parent.BackColor);
                bool fill=BackColor==ActionFill;
                Color bg=!Enabled?Soft:down?Tint:over && !fill?FlatAppearance.MouseOverBackColor:BackColor;
                Face(e.Graphics,ClientRectangle,Text,bg,!Enabled?Muted:down?Blue:ForeColor,Focused && ShowFocusCues?Blue:FlatAppearance.BorderColor,
                    Font.GetHeight(e.Graphics)/17f,fill || BackColor==Tint);
                if(Focused && ShowFocusCues && Width>12 && Height>12)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(5,5,Width-10,Height-10),ForeColor,bg);
            }
        }
        internal static bool Dark;
        static Color Ink {get{return Dark?Color.FromArgb(239,243,249):Color.FromArgb(24,40,63);}}
        static Color Blue {get{return Dark?Color.FromArgb(84,229,194):Color.FromArgb(0,110,93);}}
        static Color Muted {get{return Dark?Color.FromArgb(182,193,207):Color.FromArgb(78,95,118);}}
        static Color Canvas {get{return Dark?Color.FromArgb(12,15,19):Color.FromArgb(239,243,246);}}
        internal static Color Surface {get{return Dark?Color.FromArgb(25,28,34):Color.White;}}
        internal static Color Tint {get{return Dark?Color.FromArgb(15,57,53):Color.FromArgb(220,247,238);}}
        static Color Edge {get{return Dark?Color.FromArgb(76,87,104):Color.FromArgb(211,221,235);}}
        static Color ActionFill {get{return Color.FromArgb(0,110,93);}}
        static Color Alert {get{return Dark?Color.FromArgb(255,143,148):Color.FromArgb(183,27,41);}}
        static Color Positive {get{return Dark?Color.FromArgb(92,231,161):Color.FromArgb(0,106,57);}}
        internal static string ThemeName(bool black){
            return black?L("블랙|Black|黒|黑色|Negro|Preto|Schwarz|Noir"):L("화이트|White|白|白色|Blanco|Branco|Weiß|Blanc");
        }
        static string L(string text){return text.Split('|')[AppLang.Index];}
        readonly Button white=new Touch(),black=new Touch();
        static string Preference {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OXP3AutoBypass.Theme.txt");}}
        sealed class Brand:Label {
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
                float s=Math.Min(Height*.78f,Width*.18f),u=Math.Min(Font.GetHeight(g)/17,Width/210f);
                Round(g,new RectangleF(0,(Height-s)/2,s,s),s*.24f,ActionFill,Color.Transparent);
                Glyph(g,"bolt",s*.12f,Height/2-s*.38f,s*.76f,Color.White);
                Print(g,"Auto Bypass",new RectangleF(s+9,0,Width-s-9,Height*.62f),18*u,Ink,true);
                Print(g,"v"+BuildInfo.Version,new RectangleF(s+9,Height*.50f,Width-s-9,Height*.45f),11*u,Muted,true);
            }
        }
        static TableLayoutPanel Grid(float[] columns,params float[] rows){
            var t=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=columns.Length,RowCount=rows.Length};
            foreach(float c in columns)t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,c));
            foreach(float r in rows)t.RowStyles.Add(new RowStyle(SizeType.Percent,r));
            return t;
        }
        void Place(TableLayoutPanel grid,Control item,int col,int row,int span=1){
            item.Margin=new Padding(4);item.Dock=DockStyle.Fill;
            var button=item as Button;
            if(button!=null){
                button.AutoSize=false;button.FlatStyle=FlatStyle.Flat;
                button.UseVisualStyleBackColor=false;
            }
            var label=item as Label;
            if(label!=null && !(label is Brand)){
                label.TextAlign=ContentAlignment.MiddleLeft;label.Padding=new Padding(9,0,9,0);
                label.AutoEllipsis=true;label.UseMnemonic=false;
                label.Click+=delegate{if(label.Text.Length>0)MessageBox.Show(this,label.Text,Text);};
            }
            grid.Controls.Add(item,col,row);
            if(span>1)grid.SetColumnSpan(item,span);
        }
        void BuildDashboard(ComboBox languages,Button logs,Button copy,Button hide,Button quit){
            SuspendLayout();
            var root=Grid(new float[]{100},11,10,12,56,11);
            root.Padding=new Padding(10,6,10,6);
            var head=Grid(new float[]{25,23,17,15,10,10},100);
            Place(root,head,0,0);
            Place(head,new Brand{Text="OneX Auto Bypass"},0,0);
            Place(head,startupButton,1,0);
            Place(head,languages,2,0);languages.Dock=DockStyle.None;languages.Anchor=AnchorStyles.Left|AnchorStyles.Right;
            Place(head,hide,3,0);
            white.Text=ThemeName(false);black.Text=ThemeName(true);
            white.Click+=delegate{SwitchTheme(false);};black.Click+=delegate{SwitchTheme(true);};
            Place(head,white,4,0);Place(head,black,5,0);
            valuesLabel.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
            Place(root,valuesLabel,0,1);Place(root,deviceLabel,0,2);
            var body=Grid(new float[]{49,51},100);
            Place(root,body,0,3);
            var left=Grid(new float[]{44,23,33},19,46,17,18);
            var right=Grid(new float[]{50,50},32,18,50);
            Place(body,left,0,0);Place(body,right,1,0);
            foreach(var box in new[]{left,right}){box.Tag="panel";box.Padding=new Padding(7);}
            Place(left,new Label{Text=AppLang.T(418,"전환 잔량 (%)"),Font=new Font(Font,FontStyle.Bold)},0,0);
            Place(left,targetInput,1,0);targetInput.Dock=DockStyle.None;targetInput.Anchor=AnchorStyles.Left|AnchorStyles.Right;
            targetInput.Font=new Font(Font.FontFamily,14,FontStyle.Bold);targetInput.TextAlign=HorizontalAlignment.Center;
            Place(left,saveTarget,2,0);
            Place(left,calibrationLabel,0,1,3);
            Place(left,refreshButton,0,2);Place(left,consoleButton,1,2,2);
            Place(left,calibrateButton,0,3,3);
            statusLabel.Font=new Font(Font,FontStyle.Bold);
            Place(right,statusLabel,0,0,2);
            Place(right,startButton,0,1);Place(right,stopButton,1,1);
            details.Multiline=true;details.ReadOnly=true;details.ScrollBars=ScrollBars.Vertical;
            details.BorderStyle=BorderStyle.None;
            Place(right,details,0,2,2);
            var bottom=Grid(new float[]{34,33,33},100);
            Place(root,bottom,0,4);
            Place(bottom,logs,0,0);Place(bottom,copy,1,0);Place(bottom,quit,2,0);
            quit.Tag="exit";
            Controls.Add(root);
            try{Dark=File.ReadAllText(Preference)=="black";}catch{Dark=false;}
            PaintColors(this,Canvas);
            ResumeLayout(true);
        }
        void SwitchTheme(bool dark){
            if(Dark==dark)return;
            Dark=dark;PaintColors(this,Canvas);Invalidate(true);
            try{File.WriteAllText(Preference,dark?"black":"white");}
            catch(IOException){AppState.Log("Theme preference unavailable");}
            catch(UnauthorizedAccessException){AppState.Log("Theme preference unavailable");}
        }
        void PaintColors(Control c,Color parent){
            var b=c as Button;
            if(b!=null){
                bool selected=(b==black && Dark)||(b==white && !Dark)||b==calibrateButton;
                bool primary=b==saveTarget || b==startButton;
                b.BackColor=primary?ActionFill:selected?Tint:Surface;
                b.ForeColor=primary?Color.White:selected?Blue:(string)b.Tag=="exit"?Alert:Ink;
                b.FlatAppearance.BorderColor=primary?ActionFill:selected?Blue:Edge;
                b.FlatAppearance.MouseOverBackColor=Tint;
                return;
            }
            c.BackColor=(string)c.Tag=="panel" || c==deviceLabel || c is ComboBox?Surface:parent;
            c.ForeColor=Ink;
            if(c==valuesLabel){c.BackColor=Strip;c.ForeColor=Mint;}
            if(c==statusLabel){c.BackColor=Tint;c.ForeColor=Blue;}
            if(c==calibrationLabel || c==details || c==targetInput)c.BackColor=Soft;
            if(c is Panel || c is Form)foreach(Control child in c.Controls)PaintColors(child,c.BackColor);
        }
    }
}
