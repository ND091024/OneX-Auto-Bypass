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
            using(var p=new Pen(fg,1.85f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round}){
                if(kind=="exit"){g.DrawArc(p,3,3,18,18,-55,290);g.DrawLine(p,12,1,12,12);}
                if(kind=="hide"){g.DrawLine(p,12,3,12,15);g.DrawLine(p,6,10,12,16);g.DrawLine(p,18,10,12,16);g.DrawLine(p,3,21,21,21);}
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
                string role=Tag as string;
                if(Enabled && (role=="exit" || role=="hide") && Width>=8 && Height>=8){
                    bool quit=role=="exit";
                    Color fg=quit?Alert:Ink;
                    if(quit)bg=Dark?(over || down?Color.FromArgb(84,40,48):Color.FromArgb(55,32,38)):
                        (over || down?Color.FromArgb(255,217,221):Color.FromArgb(255,242,243));
                    var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
                    float u=Math.Min(Font.GetHeight(g)/17f,Math.Min(Height/40f,Width/118f));
                    Round(g,new RectangleF(1,1,Width-2,Height-2),9*u,bg,quit?Alert:Edge);
                    float n=Math.Min(14*u,(Width-40*u)/Math.Max(1,Text.Length*(AppLang.Index==0||AppLang.Index==2||AppLang.Index==3?1f:.66f)));
                    float span=Math.Min(Width-10*u,26*u+Text.Length*n*(AppLang.Index==0||AppLang.Index==2||AppLang.Index==3?1f:.66f));
                    Glyph(g,role,(Width-span)/2,Height/2-9*u,18*u,fg);
                    Print(g,Text,new RectangleF(26*u,0,Width-26*u,Height),n,fg,true,true);
                }else Face(e.Graphics,ClientRectangle,Text,bg,!Enabled?Muted:down?Blue:ForeColor,Focused && ShowFocusCues?Blue:FlatAppearance.BorderColor,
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
            readonly Icon mark;
            internal Brand(Icon source){mark=new Icon(source,64,64);}
            protected override void Dispose(bool disposing){
                if(disposing && mark!=null)mark.Dispose();
                base.Dispose(disposing);
            }
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
                float s=Math.Min(Height*.78f,Width*.18f),u=Math.Min(Font.GetHeight(g)/17,Width/210f);
                int size=(int)Math.Round(s);
                if(size>0)g.DrawIcon(mark,new Rectangle(0,(Height-size)/2,size,size));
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
        readonly Button pageButton=new Touch();
        readonly Label monitorState=new Label(),ruleSummary=new Label();
        readonly Label[] readings={new Label(),new Label(),new Label(),new Label()};
        TableLayoutPanel homePage,diagnosticPage,readingBar;
        bool showDetails,exitDialog;
        static string PageName(){return L("기기 · 진단|Device · Logs|機器・診断|设备与诊断|Diagnóstico|Diagnóstico|Diagnose|Diagnostic");}
        void BuildDashboard(ComboBox languages,Button logs,Button copy,Button hide,Button quit){
            SuspendLayout();
            var root=Grid(new float[]{100},13,14,60,13);
            root.Padding=new Padding(9,4,9,4);
            var head=Grid(new float[]{21,23,18,18,10,10},100);
            Place(root,head,0,0);
            Place(head,new Brand(appIcon){Text="OneX Auto Bypass"},0,0);
            Place(head,startupButton,1,0);Place(head,monitorState,2,0);
            monitorState.Font=new Font(Font,FontStyle.Bold);
            monitorState.TextAlign=ContentAlignment.MiddleCenter;
            pageButton.Text=PageName();Place(head,pageButton,3,0);
            white.Text=ThemeName(false);black.Text=ThemeName(true);
            white.Click+=delegate{SwitchTheme(false);};black.Click+=delegate{SwitchTheme(true);};
            Place(head,white,4,0);Place(head,black,5,0);
            var strip=new Panel();Place(root,strip,0,1);
            readingBar=Grid(new float[]{20,21,36,23},100);
            for(int i=0;i<readings.Length;i++){
                var item=readings[i];Place(readingBar,item,i,0);
                item.Font=new Font(Font,FontStyle.Bold);item.Margin=Padding.Empty;
                item.TextAlign=ContentAlignment.MiddleCenter;
            }
            strip.Controls.Add(readingBar);
            valuesLabel.Dock=DockStyle.Fill;valuesLabel.TextAlign=ContentAlignment.MiddleCenter;
            valuesLabel.AutoEllipsis=true;valuesLabel.Font=new Font(Font,FontStyle.Bold);
            strip.Controls.Add(valuesLabel);
            var pages=new Panel();Place(root,pages,0,2);
            homePage=Grid(new float[]{46,54},100);
            diagnosticPage=Grid(new float[]{32,34,34},24,57,19);
            pages.Controls.Add(homePage);pages.Controls.Add(diagnosticPage);diagnosticPage.Visible=false;
            var left=Grid(new float[]{51,49},17,20,43,20);
            var right=Grid(new float[]{57,43},17,43,20,20);
            Place(homePage,left,0,0);Place(homePage,right,1,0);
            foreach(var box in new[]{left,right}){box.Tag="panel";box.Padding=new Padding(6);}
            var title=new Label{Text=AppLang.T(418,"전환 잔량 (%)"),Font=new Font(Font,FontStyle.Bold)};
            Place(left,title,0,0,2);
            Place(left,targetInput,0,1);targetInput.Dock=DockStyle.None;targetInput.Anchor=AnchorStyles.Left|AnchorStyles.Right;
            targetInput.Font=new Font(Font.FontFamily,15,FontStyle.Bold);targetInput.TextAlign=HorizontalAlignment.Center;
            Place(left,saveTarget,1,1);
            Place(left,ruleSummary,0,2,2);
            Place(left,refreshButton,0,3);Place(left,consoleButton,1,3);
            Place(right,new Label{Text=L("자동 감시|Auto monitoring|自動監視|自动监控|Supervisión|Monitoramento|Überwachung|Surveillance"),Font=new Font(Font,FontStyle.Bold)},0,0,2);
            Place(right,calibrationLabel,0,1,2);
            Place(right,calibrateButton,0,2,2);
            Place(right,startButton,0,3);Place(right,stopButton,1,3);
            Place(diagnosticPage,deviceLabel,0,0,3);
            details.Multiline=true;details.ReadOnly=true;details.ScrollBars=ScrollBars.Vertical;
            details.BorderStyle=BorderStyle.None;Place(diagnosticPage,details,0,1,3);
            Place(diagnosticPage,languages,0,2);languages.Dock=DockStyle.None;languages.Anchor=AnchorStyles.Left|AnchorStyles.Right;
            Place(diagnosticPage,logs,1,2);Place(diagnosticPage,copy,2,2);
            pageButton.Click+=delegate{
                showDetails=!showDetails;
                homePage.Visible=!showDetails;diagnosticPage.Visible=showDetails;
                pageButton.Text=showDetails?L("← 메인|← Home|← ホーム|← 主页|← Inicio|← Início|← Start|← Accueil"):PageName();
                UpdateUi();
            };
            var bottom=Grid(new float[]{64,19,17},100);Place(root,bottom,0,3);
            hide.Tag="hide";quit.Tag="exit";hide.AccessibleDescription=hide.Text;
            hide.Text=L("창 숨기기|Hide|非表示|隐藏|Ocultar|Ocultar|Ausblenden|Masquer");
            quit.Text=AppLang.T(111,"앱 종료");
            statusLabel.Cursor=Cursors.Hand;
            Place(bottom,statusLabel,0,0);Place(bottom,hide,1,0);Place(bottom,quit,2,0);
            Controls.Add(root);
            try{Dark=File.ReadAllText(Preference)=="black";}catch{Dark=false;}
            PaintColors(this,Canvas);
            ResumeLayout(true);
        }
        void DrawReadings(HardwareReading snapshot){
            bool valid=snapshot!=null && snapshot.Sample.ReadSucceeded;
            readingBar.Visible=valid;valuesLabel.Visible=!valid;
            if(!valid)return;
            var s=snapshot.Sample;
            readings[0].Text=L("배터리|Battery|バッテリー|电池|Batería|Bateria|Akku|Batterie")+"\r\n"+(s.BatteryPercent<0?"—":s.BatteryPercent+"%");
            readings[1].Text=L("전원|Power|電源|电源|Alimentación|Energia|Strom|Alimentation")+"\r\n"+
                (s.Ac==AcState.Connected?L("외부 전원|AC|AC|外接|CA|CA|Netz|Secteur"):s.Ac==AcState.Disconnected?L("배터리|Battery|バッテリー|电池|Batería|Bateria|Akku|Batterie"):"—");
            readings[2].Text=L("기기 바이패스|Device bypass|バイパス|旁路|Bypass|Bypass|Bypass|Bypass")+"\r\n"+ConsoleState.DescribeEc(s.BypassMode);
            readings[3].Text=L("충전 상한|Charge limit|充電上限|充电上限|Límite de carga|Limite de carga|Ladelimit|Limite de charge")+"\r\n"+(s.ChargeLimitPercent<0?"—":s.ChargeLimitPercent+"%");
        }
        void ShowPolicy(){
            bool active=policy.Status==PolicyStatus.Monitoring;
            monitorState.Text=startupWaitActive?L("시작 대기|Starting|開始待ち|等待启动|En espera|Aguardando|Warten|En attente"):
                active?L("감시 중|Monitoring|監視中|监控中|Supervisando|Monitorando|Überwachung aktiv|Surveillance active"):
                policy.Status==PolicyStatus.Paused || policy.Status==PolicyStatus.Suspended?
                L("감시 일시 중지|Paused|一時停止|已暂停|En pausa|Em pausa|Pausiert|En pause"):
                L("감시 꺼짐|Monitor off|監視オフ|监控关闭|Sin supervisión|Inativo|Inaktiv|Arrêtée");
            monitorState.BackColor=active?Tint:Surface;monitorState.ForeColor=active?Blue:Muted;
            ruleSummary.Text=L("저장된 전환 기준|Saved thresholds|保存した基準|已保存阈值|Umbrales guardados|Limites salvos|Gespeicherte Werte|Seuils enregistrés")+
                "\r\nON ≥ "+policy.TargetPercent+"%  × "+ChargePolicy.RequiredFullSamples+"     OFF ≤ "+policy.ReleasePercent+"%\r\nOneXConsole   "+policy.RequiredLimit+"%";
            if(active && !policy.OwnsBypass && policy.FullSampleCount>0)
                ruleSummary.Text+="\r\n"+L("잔량 확인|Samples|残量確認|电量采样|Muestras|Amostras|Messungen|Mesures")+"   "+policy.FullSampleCount+" / "+ChargePolicy.RequiredFullSamples;
        }
        void ConfirmExit(){
            if(exitDialog || exiting || IsDisposed)return;
            if(busy || startupWaitActive || policy.Status==PolicyStatus.Monitoring || policy.OwnsBypass || policy.HasPendingWrite){
                exitDialog=true;
                try{
                    if(MessageBox.Show(L("감시를 중지하고 앱을 종료할까요? 앱이 켠 바이패스만 해제를 시도합니다. 창 숨기기를 누르면 감시가 계속됩니다.|Stop monitoring and exit? Only app-enabled bypass will be released if possible. Hide keeps monitoring.|監視を停止して終了しますか？アプリが有効にしたバイパスのみ解除を試みます。|停止监控并退出？仅尝试关闭本应用开启的旁路。|¿Detener y salir? Solo se intentará desactivar el bypass de la aplicación.|Parar e sair? Só será tentado desligar o bypass ativado pelo app.|Überwachung beenden? Nur von der App aktivierter Bypass wird nach Möglichkeit abgeschaltet.|Arrêter et quitter ? Seul le bypass activé par l’application sera désactivé si possible."),Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                }finally{exitDialog=false;}
            }
            if(!exiting && !IsDisposed)RequestExit();
        }
        void SwitchTheme(bool dark){
            if(Dark==dark)return;
            Dark=dark;PaintColors(this,Canvas);ShowPolicy();Invalidate(true);
            try{File.WriteAllText(Preference,dark?"black":"white");}
            catch(IOException){AppState.Log("Theme preference unavailable");}
            catch(UnauthorizedAccessException){AppState.Log("Theme preference unavailable");}
        }
        void PaintColors(Control c,Color parent){
            var b=c as Button;
            if(b!=null){
                bool selected=(b==black && Dark)||(b==white && !Dark);
                bool primary=b==startButton;
                b.BackColor=primary?ActionFill:selected?Tint:Surface;
                b.ForeColor=primary?Color.White:selected?Blue:(string)b.Tag=="exit"?Alert:Ink;
                b.FlatAppearance.BorderColor=primary?ActionFill:selected?Blue:Edge;
                b.FlatAppearance.MouseOverBackColor=Tint;
                return;
            }
            c.BackColor=(string)c.Tag=="panel" || c==deviceLabel || c is ComboBox?Surface:parent;
            c.ForeColor=Ink;
            if(c==valuesLabel || c==readingBar || c.Parent==readingBar){c.BackColor=Strip;c.ForeColor=Mint;}
            if(c==ruleSummary){c.BackColor=Tint;c.ForeColor=Blue;}
            if(c==calibrationLabel || c==details || c==targetInput)c.BackColor=Soft;
            if(c is Panel || c is Form)foreach(Control child in c.Controls)PaintColors(child,c.BackColor);
        }
    }
}
