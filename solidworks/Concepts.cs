// Concept application models built around the Rev B freewheel assembly (sketch-level, not detailed).
// Compiled together with FwFea.cs by run_fea.ps1 (C# 5). All sketches are on the Front plane (XY) and
// extruded along +Z; AddComponent5 places each component's bounding-box centre at the given point.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

public static class Concepts
{
    static SldWorks sw;
    static string dir, tplPart, tplAsm;
    static double Mm(double v) { return v / 1000.0; }

    delegate void Sketcher(SketchManager sk);

    static void L(SketchManager k, double x1, double y1, double x2, double y2) { k.CreateLine(Mm(x1), Mm(y1), 0, Mm(x2), Mm(y2), 0); }
    static void Ci(SketchManager k, double x, double y, double r) { k.CreateCircleByRadius(Mm(x), Mm(y), 0, Mm(r)); }
    static void Ar(SketchManager k, double xc, double yc, double x1, double y1, double x2, double y2)   // CCW p1 -> p2
    { k.CreateArc(Mm(xc), Mm(yc), 0, Mm(x1), Mm(y1), 0, Mm(x2), Mm(y2), 0, 1); }
    static void Poly(SketchManager k, double[] xy)
    {
        int n = xy.Length / 2;
        for (int i = 0; i < n; i++) L(k, xy[2 * i], xy[2 * i + 1], xy[(2 * i + 2) % (2 * n)], xy[(2 * i + 3) % (2 * n)]);
    }
    static void Rect(SketchManager k, double x1, double y1, double x2, double y2) { Poly(k, new double[] { x1, y1, x2, y1, x2, y2, x1, y2 }); }
    static double[] Hex(double cx, double cy, double rv, double rot)
    {
        var p = new double[12];
        for (int i = 0; i < 6; i++) { double a = (rot + 60 * i) * Math.PI / 180; p[2 * i] = cx + rv * Math.Cos(a); p[2 * i + 1] = cy + rv * Math.Sin(a); }
        return p;
    }

    // Make a part from one Front-plane sketch extruded by depth, with a colour (rgb 0..1) and transparency.
    static string Part(string name, Sketcher draw, double depth, double r, double g, double b, double trans)
    {
        ModelDoc2 m = (ModelDoc2)sw.NewDocument(tplPart, 0, 0, 0);
        m.ClearSelection2(true);
        m.Extension.SelectByID2("Front Plane", "PLANE", 0, 0, 0, false, 0, null, 0);
        SketchManager sk = m.SketchManager;
        sk.InsertSketch(true);
        sk.AddToDB = true;
        draw(sk);
        sk.AddToDB = false;
        sk.InsertSketch(true);
        m.ClearSelection2(true);
        ((Feature)m.FeatureByPositionReverse(0)).Select2(false, 0);
        if (m.FeatureManager.FeatureExtrusion2(true, false, false, 0, 0, Mm(depth), 0, false, false, false, false, 0, 0,
            false, false, false, false, true, true, true, 0, 0, false) == null) throw new Exception("extrude failed: " + name);
        m.MaterialPropertyValues = new double[] { r, g, b, 1, 1, 0.4, 0.3, trans, 0 };
        string p = System.IO.Path.Combine(dir, name + ".sldprt");
        m.ForceRebuild3(false);
        int e = m.SaveAs3(p, 0, 1);
        if (e != 0) throw new Exception("save failed " + e + " " + p);
        return p;   // left open: AddComponent5 needs the document loaded
    }

    static ModelDoc2 NewAsm() { return (ModelDoc2)sw.NewDocument(tplAsm, 0, 0, 0); }
    static void Add(ModelDoc2 asm, string path, double x, double y, double z)
    {
        int e = 0, w = 0;
        if (sw.GetOpenDocumentByName(path) == null)
        {
            int type = path.ToLower().EndsWith(".sldasm") ? (int)swDocumentTypes_e.swDocASSEMBLY : (int)swDocumentTypes_e.swDocPART;
            sw.OpenDoc6(path, type, (int)swOpenDocOptions_e.swOpenDocOptions_Silent, "", ref e, ref w);
        }
        sw.ActivateDoc3(asm.GetTitle(), false, 0, ref e);
        if (((AssemblyDoc)asm).AddComponent5(path, 0, "", false, "", Mm(x), Mm(y), Mm(z)) == null) throw new Exception("add failed " + path);
    }
    static string Finish(ModelDoc2 asm, string name, string[] views)
    {
        asm.ForceRebuild3(false);
        string p = System.IO.Path.Combine(dir, name + ".sldasm");
        int e = asm.SaveAs3(p, 0, 1);
        var o = name + " saved " + e;
        foreach (string v in views)
        {
            asm.ShowNamedView2(v, -1);
            asm.ViewZoomtofit2();
            string png = System.IO.Path.Combine(dir, name + "_" + v.Trim('*').ToLower() + ".png");
            o += "; " + v + " png " + asm.SaveAs3(png, 0, 1);
        }
        return o;
    }

    public static string Build(string clutchAsm, string outDir)
    {
        sw = (SldWorks)Marshal.GetActiveObject("SldWorks.Application");
        dir = outDir;
        System.IO.Directory.CreateDirectory(dir);
        tplPart = sw.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swDefaultTemplatePart);
        tplAsm = sw.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swDefaultTemplateAssembly);
        var log = new List<string>();
        double zc = 10.3;   // clutch assembly bounding-box centre in z (side plates -2 .. 22.6)

        // ---------- 1) cart / wheelchair wheel with hill-holder ----------
        string tire = Part("C1_Tire", delegate (SketchManager k) { Ci(k, 0, 0, 63); Ci(k, 0, 0, 50.2); }, 22, 0.13, 0.13, 0.14, 0);
        Sketcher fork = delegate (SketchManager k)
        {
            L(k, -16, 0, -16, 95); L(k, -16, 95, 16, 95); L(k, 16, 95, 16, 0); Ar(k, 0, 0, -16, 0, 16, 0); Ci(k, 0, 0, 6);
        };
        string forkP = Part("C1_ForkPlate", fork, 5, 0.17, 0.40, 0.75, 0);
        string axle = Part("C1_Axle", delegate (SketchManager k) { Ci(k, 0, 0, 6); }, 44, 0.75, 0.75, 0.78, 0);
        string bridge = Part("C1_ForkBridge", delegate (SketchManager k) { Rect(k, -16, 95, 16, 101); }, 36.6, 0.17, 0.40, 0.75, 0);
        string mount = Part("C1_MountPlate", delegate (SketchManager k) { Rect(k, -40, 101, 40, 106); }, 60, 0.35, 0.35, 0.38, 0);
        double tn = Math.Tan(6 * Math.PI / 180);
        string ramp = Part("C1_Ramp", delegate (SketchManager k)
        {
            // ramp surface tangent to the tire (R63) on a 6 deg slope, rising to the right
            double y0 = -63 / Math.Cos(6 * Math.PI / 180);
            Poly(k, new double[] { -170, y0 - 170 * tn, 170, y0 + 170 * tn, 170, y0 - 10 + 170 * tn, -170, y0 - 10 - 170 * tn });
        }, 90, 0.80, 0.78, 0.72, 0);
        ModelDoc2 a1 = NewAsm();
        Add(a1, clutchAsm, 0, 0, zc);
        Add(a1, tire, 0, 0, zc);
        Add(a1, forkP, 0, 39.5, -5.5);
        Add(a1, forkP, 0, 39.5, 26.1);
        Add(a1, axle, 0, 0, zc);
        Add(a1, bridge, 0, 98, zc);
        Add(a1, mount, 0, 103.5, zc);
        Add(a1, ramp, 0, -63 / Math.Cos(6 * Math.PI / 180) - 5, zc);
        log.Add(Finish(a1, "App1_HillHolderWheel", new string[] { "*Trimetric", "*Front" }));

        // ---------- 2) winch / hoist drum with anti-backdrive ----------
        string coil = Part("C2_RopeCoil", delegate (SketchManager k) { Ci(k, 0, 0, 54); Ci(k, 0, 0, 50.2); }, 18, 0.80, 0.62, 0.38, 0);
        string flange = Part("C2_DrumFlange", delegate (SketchManager k) { Ci(k, 0, 0, 66); Ci(k, 0, 0, 40); }, 3, 0.55, 0.57, 0.60, 0);
        // rope leaves the drum on the left: the hanging load pulls the drum counter-clockwise = the locking direction
        string rope = Part("C2_Rope", delegate (SketchManager k) { Rect(k, -55, -230, -50.2, 0); }, 5, 0.80, 0.62, 0.38, 0);
        string load = Part("C2_Load", delegate (SketchManager k) { Rect(k, -76, -275, -30, -230); }, 30, 0.95, 0.75, 0.10, 0);
        string side = Part("C2_FramePlate", delegate (SketchManager k)
        {
            L(k, -20, 0, -20, 150); L(k, -20, 150, 20, 150); L(k, 20, 150, 20, 0); Ar(k, 0, 0, -20, 0, 20, 0); Ci(k, 0, 0, 6);
        }, 4, 0.17, 0.40, 0.75, 0);
        string axle2 = Part("C2_Axle", delegate (SketchManager k) { Ci(k, 0, 0, 6); }, 48, 0.75, 0.75, 0.78, 0);
        string tube = Part("C2_FrameTube", delegate (SketchManager k) { Rect(k, -90, 150, 90, 175); }, 60, 0.30, 0.30, 0.33, 0);
        ModelDoc2 a2 = NewAsm();
        Add(a2, clutchAsm, 0, 0, zc);
        Add(a2, coil, 0, 0, zc);
        Add(a2, flange, 0, 0, -1.4);
        Add(a2, flange, 0, 0, 22.0);
        Add(a2, rope, -52.6, -115, zc);
        Add(a2, load, -53, -252.5, zc);
        Add(a2, side, 0, 65, -7);
        Add(a2, side, 0, 65, 27.6);
        Add(a2, axle2, 0, 0, zc);
        Add(a2, tube, 0, 162.5, zc);
        log.Add(Finish(a2, "App2_WinchBackstop", new string[] { "*Trimetric", "*Front" }));

        // ---------- 3) gearless 1/4" ratchet concept (scaled-down clutch with a hexagonal inner race) ----------
        double R = 13, rr = 2.5, al = 7 * Math.PI / 180;
        double d = (R - rr) * Math.Cos(al) - rr, s = (R - rr) * Math.Sin(al);
        string head = Part("C3_HeadRing", delegate (SketchManager k) { Ci(k, 0, 0, 21); Ci(k, 0, 0, R); }, 12, 0.45, 0.47, 0.50, 0.55);
        string handle = Part("C3_Handle", delegate (SketchManager k)
        {
            L(k, 18, 7, 185, 7); Ar(k, 185, 0, 185, -7, 185, 7); L(k, 185, -7, 18, -7); Ar(k, 0, 0, 18, -7, 18, 7);
        }, 9, 0.45, 0.47, 0.50, 0);
        string grip = Part("C3_Grip", delegate (SketchManager k)
        {
            L(k, 95, 9, 185, 9); Ar(k, 185, 0, 185, -9, 185, 9); L(k, 185, -9, 95, -9); L(k, 95, -9, 95, 9);
        }, 13, 0.75, 0.10, 0.10, 0);
        string hexRace = Part("C3_HexRace", delegate (SketchManager k) { Poly(k, Hex(0, 0, d / Math.Cos(Math.PI / 6), 0)); }, 12, 0.85, 0.65, 0.20, 0);
        string roller = Part("C3_Roller", delegate (SketchManager k) { Ci(k, 0, 0, rr); }, 10, 0.20, 0.45, 0.85, 0);
        string drive = Part("C3_SquareDrive", delegate (SketchManager k) { Rect(k, -3.175, -3.175, 3.175, 3.175); }, 8, 0.80, 0.80, 0.82, 0);
        string socket = Part("C3_Socket", delegate (SketchManager k) { Ci(k, 0, 0, 8.5); Poly(k, Hex(0, 0, 5.0 / Math.Cos(Math.PI / 6), 30)); }, 22, 0.80, 0.80, 0.82, 0);
        ModelDoc2 a3 = NewAsm();
        Add(a3, head, 0, 0, 6);
        Add(a3, handle, 105, 0, 6);      // bbox x 18 .. 192
        Add(a3, grip, 144.5, 0, 6);      // bbox x 95 .. 194
        Add(a3, hexRace, 0, 0, 6);
        for (int i = 0; i < 6; i++)
        {
            double phi = (30 + 60 * i) * Math.PI / 180;   // flat normals
            double cx = (d + rr) * Math.Cos(phi) - s * Math.Sin(phi), cy = (d + rr) * Math.Sin(phi) + s * Math.Cos(phi);
            Add(a3, roller, cx, cy, 6);
        }
        Add(a3, drive, 0, 0, -4);
        Add(a3, socket, 0, 0, -19);
        log.Add(Finish(a3, "App3_GearlessRatchet", new string[] { "*Trimetric", "*Front" }));
        return string.Join("\n", log.ToArray());
    }
}
