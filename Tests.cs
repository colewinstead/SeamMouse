using System;
using System.Drawing;

class Tests
{
    static int checks;
    static void Check(Rectangle[] screens, Point a, Point b, int dx, int dy, Point expected)
    {
        Point result;
        bool move = Mapping.TryMap(screens, a, b, dx, dy, out result);
        if (move != (expected != b) || (move && expected != result))
            throw new Exception("From " + a + " via " + b + " expected " + expected + " got " + result);
        checks++;
    }

    static void Main()
    {
        var left = new Rectangle(-2560, 0, 2560, 1440);
        var right = new Rectangle(0, 0, 1920, 1080);
        var pair = new[] { left, right };
        for (int y = 0; y < 1440; y++)
        {
            Point a = new Point(-1, y);
            int v = (int)Math.Round(y * 1079.0 / 1439);
            Check(pair, a, y < 1080 ? new Point(3,y) : a, 1, 0, new Point(y < 1080 ? 3 : 0,v));
        }
        for (int y = 0; y < 1080; y++)
            Check(pair, new Point(0,y), new Point(-2,y), -1, 0,
                  new Point(-2,(int)Math.Round(y * 1439.0 / 1079)));
        var stacked = new[] { new Rectangle(-320,-1440,2560,1440), right };
        Check(stacked,new Point(960,-1),new Point(960,2),0,1,new Point(960,2));
        Check(stacked,new Point(-320,-1),new Point(-320,-1),0,1,new Point(0,0));
        Check(stacked,new Point(0,0),new Point(0,-3),0,-1,new Point(-320,-3));
        Check(stacked,new Point(320,-1),new Point(320,1),0,1,new Point(480,1));
        Point edge = new Point(-1,1300);
        Check(pair,edge,edge,0,1,edge);
        Check(pair,edge,edge,-1,0,edge);
        Check(pair,new Point(-2,1300),edge,1,0,edge);
        Check(pair,new Point(-500,700),new Point(1,700),1,0,new Point(1,700));
        Check(new[]{left,new Rectangle(1,0,1920,1080)},edge,edge,1,0,edge);
        var split = new[]{left,right,new Rectangle(0,1080,1920,1080)};
        Check(split,new Point(-1,700),new Point(1,700),1,0,new Point(1,700));
        Check(split,new Point(1,700),new Point(-1,700),-1,0,new Point(-1,700));
        Check(new[]{left,right,new Rectangle(1920,0,800,600)},edge,edge,1,0,new Point(0,975));
        var desk = new[]{new Rectangle(-1920,165,1920,1080), new Rectangle(0,0,2560,1440)};
        Check(desk,new Point(2,1400),new Point(-3,1244),-5,0,new Point(-3,1215));
        Check(desk,new Point(2,40),new Point(-3,165),-5,0,new Point(-3,195));
        Check(desk,new Point(-2,1244),new Point(3,1244),5,0,new Point(3,1439));
        int[,] offsets = {{0,10},{-10,0}};
        Point result;
        if (!Mapping.TryMap(desk,new Point(-1,705),new Point(2,705),3,0,out result,offsets)
            || result != new Point(2,576)) throw new Exception("Right offset");
        if (!Mapping.TryMap(desk,new Point(1,576),new Point(-2,576),-3,0,out result,offsets)
            || result != new Point(-2,705)) throw new Exception("Left offset");
        if (!Mapping.TryMap(stacked,new Point(320,-1),new Point(320,1),0,1,out result,offsets)
            || result != new Point(288,1)) throw new Exception("Stacked offset");
        for (int y = 165; y <= 1244; y++)
        {
            Point source = new Point(-2,y), sample = new Point(1,y);
            Point expected = new Point(2,(int)Math.Round((y-165)*1439.0/1079));
            if (Mapping.TryMap(desk,source,sample,3,0,out result))
            {
                if (!Mapping.RefreshTarget(desk,source,sample,new Point(2,y),3,0,null,ref result)
                    || result != expected) throw new Exception("Moving crossing at " + y);
                checks++;
            }
            Check(desk,expected,new Point(-2,Math.Max(165,Math.Min(1244,expected.Y))),-4,0,source);
        }
        Check(desk,new Point(-2,330),new Point(2,330),0,1,new Point(2,220));
        if (Mapping.RefreshTarget(desk,new Point(-2,330),new Point(2,330),new Point(-1,330),
            4,0,null,ref result)) throw new Exception("Stale crossing");
        Console.WriteLine((checks+4) + " mapping checks passed.");
    }
}
