// Work-area calculations use physical pixels, while design limits are in DIPs.
using System;
using System.Drawing;

internal static class WindowLayout {
    static int Scaled(int value,int dpi){return Math.Max(1,(int)Math.Round(value*Math.Max(96,dpi)/96.0));}
    static int Fit(int n,int limit){return Math.Max(1,Math.Min(n,Math.Max(1,limit)));}
    static Size Interior(Rectangle work,int dpi){
        int mx=Fit(Scaled(20,dpi),work.Width/32),my=Fit(Scaled(16,dpi),work.Height/32);
        return new Size(Math.Max(1,work.Width-2*mx),Math.Max(1,work.Height-2*my));
    }
    internal static Size Minimum(Rectangle work,int dpi){
        var room=Interior(work,dpi);return new Size(Fit(Scaled(520,dpi),room.Width),Fit(Scaled(350,dpi),room.Height));
    }
    internal static Rectangle Initial(Rectangle work,int dpi){
        var room=Interior(work,dpi);var min=Minimum(work,dpi);
        int w=Fit(Math.Max(min.Width,Math.Min(Scaled(1440,dpi),(int)Math.Round(work.Width*.92))),room.Width);
        int h=Fit(Math.Max(min.Height,Math.Min(Scaled(920,dpi),(int)Math.Round(work.Height*.91))),room.Height);
        return new Rectangle(work.Left+(work.Width-w)/2,work.Top+(work.Height-h)/2,w,h);
    }
    internal static Rectangle Constrain(Rectangle desired,Rectangle work,int dpi){
        var min=Minimum(work,dpi);
        int w=Fit(Math.Max(min.Width,desired.Width),work.Width),h=Fit(Math.Max(min.Height,desired.Height),work.Height);
        return new Rectangle(Math.Max(work.Left,Math.Min(work.Right-w,desired.Left)),
            Math.Max(work.Top,Math.Min(work.Bottom-h,desired.Top)),w,h);
    }
}
