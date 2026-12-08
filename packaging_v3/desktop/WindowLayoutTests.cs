using System;
using System.Drawing;
internal static class WindowLayoutTests {
    static void Check(bool value){if(!value)throw new Exception("Window work-area contract failed.");}
    public static int Main(){
        foreach(var work in new[]{new Rectangle(0,0,1280,760),new Rectangle(-1920,80,1920,1000),new Rectangle(2560,-700,2560,1360),new Rectangle(20,30,600,350),new Rectangle(100,120,360,270)})
        foreach(var dpi in new[]{96,120,144,192}){
            var first=WindowLayout.Initial(work,dpi);var min=WindowLayout.Minimum(work,dpi);
            Check(work.Contains(first));Check(first.Width<work.Width&&first.Height<work.Height);
            Check(first.Width>=min.Width&&first.Height>=min.Height);
            Check(Math.Abs((first.Left-work.Left)-(work.Right-first.Right))<=1);
            var off=WindowLayout.Constrain(new Rectangle(-9999,9999,8000,6000),work,dpi);
            Check(work.Contains(off));Check(off.Width>=min.Width&&off.Height>=min.Height);
        }
        Console.WriteLine("PASS 20 work-area/DPI combinations covering small, offset, and multiple-monitor coordinates.");return 0;
    }
}
