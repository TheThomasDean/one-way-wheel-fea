// Lock-load FEA of the roller-clutch freewheel, driven through the SOLIDWORKS Simulation API.
// Compiled at run time by run_fea.ps1 (Add-Type, C# 5).
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using SolidWorks.Interop.cosworks;

public static class FwFea
{
    const string SimDll = @"C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\Simulation\cosworks.dll";
    const string Mat = "AISI 4340 Steel, normalized";

    static SldWorks Sw()
    {
        try { return (SldWorks)Marshal.GetActiveObject("SldWorks.Application"); }
        catch (COMException)
        {
            SldWorks s = (SldWorks)Activator.CreateInstance(Type.GetTypeFromProgID("SldWorks.Application"));
            s.Visible = true;
            return s;
        }
    }

    static List<Face2> Faces(Component2 c)
    {
        var r = new List<Face2>();
        object info;
        object[] bodies = (object[])c.GetBodies3((int)swBodyType_e.swSolidBody, out info);
        if (bodies == null) return r;
        foreach (object b in bodies)
            foreach (object f in (object[])((Body2)b).GetFaces()) r.Add((Face2)f);
        return r;
    }
    static double CylR(Face2 f)
    {
        Surface s = (Surface)f.GetSurface();
        if (!s.IsCylinder()) return -1;
        return ((double[])s.CylinderParams)[6];
    }
    static double[] PlaneN(Face2 f)
    {
        Surface s = (Surface)f.GetSurface();
        if (!s.IsPlane()) return null;
        return (double[])s.PlaneParams;
    }
    static bool Near(double a, double b, double tol) { return Math.Abs(a - b) < tol; }

    static Dictionary<string, Component2> Comps(AssemblyDoc asm)
    {
        var d = new Dictionary<string, Component2>();
        foreach (object o in (object[])asm.GetComponents(true)) { var c = (Component2)o; d[c.Name2] = c; }
        return d;
    }

    // Open the saved assembly, suppress the side plates (they carry no lock load) and save an FEA copy.
    public static string Prepare(string asmPath, string feaPath)
    {
        SldWorks sw = Sw();
        int e = 0, w = 0;
        ModelDoc2 doc = sw.OpenDoc6(asmPath, (int)swDocumentTypes_e.swDocASSEMBLY, 0, "", ref e, ref w);
        if (doc == null) return "open failed " + e;
        sw.ActivateDoc3(doc.GetTitle(), false, 0, ref e);
        foreach (var kv in Comps((AssemblyDoc)doc))
            if (kv.Key.StartsWith("FW_SidePlate"))
                kv.Value.SetSuppression2((int)swComponentSuppressionState_e.swComponentSuppressed);
        doc.ForceRebuild3(false);
        int se = doc.SaveAs3(feaPath, 0, 1);
        return "saved FEA copy code " + se + " -> " + doc.GetPathName();
    }

    // ---------------- plane-strain slice model ----------------
    // The lock problem is uniform along the axis, so the FEA uses a thin axial slice of the
    // cross-section (hub, wheel and 6 rollers all tMm thick) with roller/slider restraints on
    // both flat faces (plane strain). Torque is scaled by roller length / tMm afterwards.
    // The M4 side-plate holes are left out of the slice (they sit inside the hub, off the load path).
    static double Mm(double v) { return v / 1000.0; }
    static void FrontSketch(ModelDoc2 m)
    {
        m.ClearSelection2(true);
        if (!m.Extension.SelectByID2("Front Plane", "PLANE", 0, 0, 0, false, 0, null, 0)) throw new Exception("no Front Plane");
        m.SketchManager.InsertSketch(true);
        m.SketchManager.AddToDB = true;
    }
    static void CloseSketchSelect(ModelDoc2 m)
    {
        m.SketchManager.AddToDB = false;
        m.SketchManager.InsertSketch(true);
        m.ClearSelection2(true);
        ((Feature)m.FeatureByPositionReverse(0)).Select2(false, 0);
    }
    static void Circ(ModelDoc2 m, double x, double y, double r) { m.SketchManager.CreateCircleByRadius(Mm(x), Mm(y), 0, Mm(r)); }
    static void Ln(ModelDoc2 m, double x1, double y1, double x2, double y2) { m.SketchManager.CreateLine(Mm(x1), Mm(y1), 0, Mm(x2), Mm(y2), 0); }
    static void ArcO(ModelDoc2 m, double x1, double y1, double x2, double y2) { m.SketchManager.CreateArc(0, 0, 0, Mm(x1), Mm(y1), 0, Mm(x2), Mm(y2), 0, 1); }
    static void Ext(ModelDoc2 m, double depth)
    {
        if (m.FeatureManager.FeatureExtrusion2(true, false, false, 0, 0, Mm(depth), 0, false, false, false, false, 0, 0,
            false, false, false, false, true, true, true, 0, 0, false) == null) throw new Exception("extrude failed");
    }
    static void CutAll(ModelDoc2 m)
    {
        if (m.FeatureManager.FeatureCut4(false, false, false, 1, 1, 0.01, 0.01, false, false, false, false, 0, 0,
            false, false, false, false, false, true, true, false, true, false, 0, 0, false, false) == null) throw new Exception("cut failed");
    }
    static string SaveDoc(ModelDoc2 m, string path)
    {
        m.ForceRebuild3(false);
        int e = m.SaveAs3(path, 0, 1);
        if (e != 0) throw new Exception("save failed " + e + " " + path);
        return path;
    }

    // Radial clearance (mm) left between each roller and the bore at the start. With an exact-tangent start,
    // mesh faceting makes the roller overlap both races and contact ejects it from the wedge.
    public static double StartGap = 0.010;
    public static string BuildSlice(string outDir, double t)
    {
        SldWorks sw = Sw();
        System.IO.Directory.CreateDirectory(outDir);
        string tplPart = sw.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swDefaultTemplatePart);
        string tplAsm = sw.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swDefaultTemplateAssembly);
        double R = 25.0, r = 3.0, al = 7.0 * Math.PI / 180, Rl = 24.9, sWall = -4.7, Rw = 50.0, bore = 6.0, dflat = 5.0;
        int N = 6;
        double d = (R - r) * Math.Cos(al) - r, Rout = R + 1.0;
        double s = Math.Sqrt(Math.Pow(R - r - StartGap, 2) - Math.Pow(d + r, 2));   // roller centre along ramp, StartGap short of the bore

        ModelDoc2 hub = (ModelDoc2)sw.NewDocument(tplPart, 0, 0, 0);
        FrontSketch(hub); Circ(hub, 0, 0, Rl); CloseSketchSelect(hub); Ext(hub, t);
        FrontSketch(hub);
        for (int k = 0; k < N; k++)
        {
            double phi = (90 + 360.0 * k / N) * Math.PI / 180;
            double nx = Math.Cos(phi), ny = Math.Sin(phi), tx = -Math.Sin(phi), ty = Math.Cos(phi);
            double wx = d * nx + sWall * tx, wy = d * ny + sWall * ty;
            double nw = Math.Sqrt(Rout * Rout - sWall * sWall);
            double wox = nw * nx + sWall * tx, woy = nw * ny + sWall * ty;
            double se = Math.Sqrt(Rout * Rout - d * d);
            double ex = d * nx + se * tx, ey = d * ny + se * ty;
            Ln(hub, wx, wy, ex, ey); ArcO(hub, wox, woy, ex, ey); Ln(hub, wox, woy, wx, wy);
        }
        double x0 = Math.Sqrt(bore * bore - dflat * dflat);
        ArcO(hub, x0, -dflat, -x0, -dflat); Ln(hub, -x0, -dflat, x0, -dflat);
        CloseSketchSelect(hub); CutAll(hub);
        string hubP = SaveDoc(hub, System.IO.Path.Combine(outDir, "FS_Hub.sldprt"));

        ModelDoc2 wh = (ModelDoc2)sw.NewDocument(tplPart, 0, 0, 0);
        FrontSketch(wh); Circ(wh, 0, 0, Rw); Circ(wh, 0, 0, R); CloseSketchSelect(wh); Ext(wh, t);
        string whP = SaveDoc(wh, System.IO.Path.Combine(outDir, "FS_Wheel.sldprt"));

        ModelDoc2 ro = (ModelDoc2)sw.NewDocument(tplPart, 0, 0, 0);
        FrontSketch(ro); Circ(ro, 0, 0, r); CloseSketchSelect(ro); Ext(ro, t);
        string roP = SaveDoc(ro, System.IO.Path.Combine(outDir, "FS_Roller.sldprt"));

        ModelDoc2 asmDoc = (ModelDoc2)sw.NewDocument(tplAsm, 0, 0, 0);
        AssemblyDoc asm = (AssemblyDoc)asmDoc;
        asm.AddComponent5(hubP, 0, "", false, "", 0, 0, Mm(t / 2));
        asm.AddComponent5(whP, 0, "", false, "", 0, 0, Mm(t / 2));
        for (int k = 0; k < N; k++)
        {
            double phi = (90 + 360.0 * k / N) * Math.PI / 180;
            double cx = (d + r) * Math.Cos(phi) - s * Math.Sin(phi), cy = (d + r) * Math.Sin(phi) + s * Math.Cos(phi);
            asm.AddComponent5(roP, 0, "", false, "", Mm(cx), Mm(cy), Mm(t / 2));
        }
        asmDoc.ForceRebuild3(false);
        asmDoc.ViewZoomtofit2();
        string ap = SaveDoc(asmDoc, System.IO.Path.Combine(outDir, "FS_Slice.sldasm"));
        return "slice built: " + ap + " (t = " + t + " mm, roller s = " + s.ToString("F4") + " mm, start gap " + StartGap + " mm)";
    }

    // ---------------- locked-state model ----------------
    // At lock every roller sticks and is a two-force member, so the forces it puts on the races are known
    // from geometry (hand calc). This model leaves the rollers out and applies those forces on 2b-wide
    // strips (the Hertz contact width) split into the hub flats and the wheel bore. No contact, so it is linear.
    // Geometry of the locked-state model (mm). Defaults are Rev B; set from run_fea.ps1 for other revisions.
    public static double RaceR = 30.0, RollR = 4.0, AlphaDeg = 7.0, Rland = 29.9, SWallPos = -5.231, Rwheel = 50.0, BoreR = 6.0, DFlat = 5.0;
    public static double HalfWidth = 0.0635;  // Hertz half-width b (mm), from python/handcalc.py

    static void LockGeom(int k, out double phi, out double thB, out double thH, out double rH)
    {
        double a = AlphaDeg * Math.PI / 180, d = (RaceR - RollR) * Math.Cos(a) - RollR, s = (RaceR - RollR) * Math.Sin(a);
        phi = (90 + 60.0 * k) * Math.PI / 180;
        thB = phi + Math.Atan2(s, d + RollR);    // bore contact: on the radial line through the roller centre
        thH = phi + Math.Atan2(s, d);         // flat contact: directly under the roller centre
        rH = Math.Sqrt(d * d + s * s);
    }

    public static string BuildLocked(string outDir, double t)
    {
        SldWorks sw = Sw();
        System.IO.Directory.CreateDirectory(outDir);
        string tplPart = sw.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swDefaultTemplatePart);
        string tplAsm = sw.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swDefaultTemplateAssembly);
        double a = AlphaDeg * Math.PI / 180, d = (RaceR - RollR) * Math.Cos(a) - RollR, s = (RaceR - RollR) * Math.Sin(a), Rout = RaceR + 1.0, b = HalfWidth;
        int N = 6;

        ModelDoc2 hub = (ModelDoc2)sw.NewDocument(tplPart, 0, 0, 0);
        FrontSketch(hub); Circ(hub, 0, 0, Rland); CloseSketchSelect(hub); Ext(hub, t);
        FrontSketch(hub);
        for (int k = 0; k < N; k++)
        {
            double phi = (90 + 360.0 * k / N) * Math.PI / 180;
            double nx = Math.Cos(phi), ny = Math.Sin(phi), tx = -Math.Sin(phi), ty = Math.Cos(phi);
            Func<double, double> X = sv => d * nx + sv * tx;
            Func<double, double> Y = sv => d * ny + sv * ty;
            double nw = Math.Sqrt(Rout * Rout - SWallPos * SWallPos);
            double wox = nw * nx + SWallPos * tx, woy = nw * ny + SWallPos * ty;
            double se = Math.Sqrt(Rout * Rout - d * d);
            // ramp flat in three pieces with a 0.5 um kink, so the 2b contact strip stays its own face
            // (SOLIDWORKS merges collinear pieces back into one face)
            double e = 0.0005;
            double Bx = X(s + b) + e * nx, By = Y(s + b) + e * ny;
            Ln(hub, X(SWallPos), Y(SWallPos), X(s - b), Y(s - b));
            Ln(hub, X(s - b), Y(s - b), Bx, By);
            Ln(hub, Bx, By, X(se), Y(se));
            ArcO(hub, wox, woy, X(se), Y(se));
            Ln(hub, wox, woy, X(SWallPos), Y(SWallPos));
        }
        double x0 = Math.Sqrt(BoreR * BoreR - DFlat * DFlat);
        ArcO(hub, x0, -DFlat, -x0, -DFlat); Ln(hub, -x0, -DFlat, x0, -DFlat);
        CloseSketchSelect(hub); CutAll(hub);
        string hubP = SaveDoc(hub, System.IO.Path.Combine(outDir, "FL_Hub.sldprt"));

        // wheel: bore drawn as 12 arcs, 6 of them 2b-wide contact strips
        ModelDoc2 wh = (ModelDoc2)sw.NewDocument(tplPart, 0, 0, 0);
        FrontSketch(wh); Circ(wh, 0, 0, Rwheel);
        double del = b / RaceR;
        var angs = new List<double>();
        for (int k = 0; k < N; k++) { double phi, thB, thH, rH; LockGeom(k, out phi, out thB, out thH, out rH); angs.Add(thB - del); angs.Add(thB + del); }
        for (int i = 0; i < angs.Count; i++)
        {
            double a1 = angs[i], a2 = angs[(i + 1) % angs.Count];
            double x1 = RaceR * Math.Cos(a1), y1 = RaceR * Math.Sin(a1), x2 = RaceR * Math.Cos(a2), y2 = RaceR * Math.Sin(a2);
            // contact strips are straight chords (0.07 um off the circle) so they stay separate faces
            if (i % 2 == 0) Ln(wh, x1, y1, x2, y2); else ArcO(wh, x1, y1, x2, y2);
        }
        CloseSketchSelect(wh); Ext(wh, t);
        string whP = SaveDoc(wh, System.IO.Path.Combine(outDir, "FL_Wheel.sldprt"));

        ModelDoc2 asmDoc = (ModelDoc2)sw.NewDocument(tplAsm, 0, 0, 0);
        AssemblyDoc asm = (AssemblyDoc)asmDoc;
        asm.AddComponent5(hubP, 0, "", false, "", 0, 0, Mm(t / 2));
        asm.AddComponent5(whP, 0, "", false, "", 0, 0, Mm(t / 2));
        asmDoc.ForceRebuild3(false); asmDoc.ViewZoomtofit2();
        string ap = SaveDoc(asmDoc, System.IO.Path.Combine(outDir, "FL_Locked.sldasm"));
        return "locked model built: " + ap;
    }

    // Linear static study of the locked state at torque T (N.m, full roller length L mm) on a t mm slice.
    public static bool LockedReport = false;
    public static double CircSign = 1;   // flips the circumferential load sense if SOLIDWORKS's cylinder axis points -Z
    public static string RunLocked(string studyName, double T, double L, double t, double globalMm, double stripMm)
    {
        var o = new System.Text.StringBuilder();
        SldWorks sw = Sw();
        ModelDoc2 doc = (ModelDoc2)sw.ActiveDoc;
        var comps = Comps((AssemblyDoc)doc);
        double a = AlphaDeg * Math.PI / 180;
        // forces per roller on this slice: tangential at the bore from torque, normal from the two-force line (alpha/2 off normal)
        double Ft = T / (6 * RaceR / 1000) * t / L, Fn = Ft / Math.Tan(a / 2);
        o.AppendLine(string.Format("per roller on slice: Fn = {0:F2} N, Ft = {1:F3} N  (full length: {2:F0} N, {3:F1} N)", Fn, Ft, Fn * L / t, Ft * L / t));

        var hubFix = new List<object>(); var zFaces = new List<object>(); Face2 od = null;
        var hubStrips = new Face2[6]; var boreStrips = new Face2[6]; Face2 boreCyl = null;
        foreach (var kv in comps)
        {
            foreach (Face2 f in Faces(kv.Value))
            {
                double r = CylR(f); double[] box = (double[])f.GetBox(); double[] pn = PlaneN(f);
                double cx = (box[0] + box[3]) / 2 * 1000, cy = (box[1] + box[4]) / 2 * 1000;
                double ang = Math.Atan2(cy, cx);
                if (pn != null && Math.Abs(pn[2]) > 0.9) { zFaces.Add(f); continue; }
                for (int k = 0; k < 6; k++)
                {
                    double phi, thB, thH, rH; LockGeom(k, out phi, out thB, out thH, out rH);
                    double hx = rH * Math.Cos(thH), hy = rH * Math.Sin(thH), bx = RaceR * Math.Cos(thB), by = RaceR * Math.Sin(thB);
                    if (kv.Key.StartsWith("FL_Hub") && pn != null && Math.Abs(cx - hx) < 0.03 && Math.Abs(cy - hy) < 0.03) hubStrips[k] = f;
                    if (kv.Key.StartsWith("FL_Wheel") && pn != null && Math.Abs(cx - bx) < 0.05 && Math.Abs(cy - by) < 0.05) boreStrips[k] = f;
                }
                if (kv.Key.StartsWith("FL_Wheel") && Near(r, RaceR / 1000, 1e-5)) boreCyl = f;
                if (kv.Key.StartsWith("FL_Hub"))
                {
                    if (Near(r, BoreR / 1000, 1e-5)) hubFix.Add(f);
                    if (pn != null && Near(box[1], -DFlat / 1000, 1e-4) && Near(box[4], -DFlat / 1000, 1e-4) && Math.Abs(box[0]) < 0.004) hubFix.Add(f);
                }
                if (kv.Key.StartsWith("FL_Wheel") && Near(r, Rwheel / 1000, 1e-5)) od = f;
            }
        }
        int nh = 0, nb = 0; for (int k = 0; k < 6; k++) { if (hubStrips[k] != null) nh++; if (boreStrips[k] != null) nb++; }
        o.AppendLine(string.Format("faces: hubFix={0} od={1} hubStrips={2} boreStrips={3} zFaces={4}", hubFix.Count, od != null, nh, nb, zFaces.Count));
        if (nh != 6 || nb != 6 || od == null || boreCyl == null || hubFix.Count < 2) return o.ToString() + "face search failed";

        CosmosWorks cw = Cw(sw);
        CWStudyManager sm = (CWStudyManager)((CWModelDoc)cw.ActiveDoc).StudyManager;
        int err;
        CWStudy st = (CWStudy)sm.CreateNewStudy3(studyName, (int)swsAnalysisStudyType_e.swsAnalysisStudyTypeStatic, 0, out err);
        CWSolidManager solids = (CWSolidManager)st.SolidManager;
        for (int i = 0; i < solids.ComponentCount; i++)
            solids.SetLibraryMaterialToAllBodiesByCompName(((CWSolidComponent)solids.GetComponentAt(i, out err)).ComponentName, "solidworks materials", Mat);
        CWStaticStudyOptions so = (CWStaticStudyOptions)st.StaticStudyOptions;
        so.SolverType = (int)swsSolverType_e.swsSolverTypeDirectSparse;

        CWLoadsAndRestraintsManager lr = (CWLoadsAndRestraintsManager)st.LoadsAndRestraintsManager;
        lr.AddRestraint((int)swsRestraintType_e.swsRestraintTypeFixed, hubFix.ToArray(), null, out err);
        CWRestraint drive = (CWRestraint)lr.AddRestraint((int)swsRestraintType_e.swsRestraintTypeCylindricalFaces, new object[] { od }, null, out err);
        drive.RestraintBeginEdit(); drive.SetTranslationComponentsValues2(false, true, false, 0, 0, 0); drive.RestraintEndEdit();
        lr.AddRestraint((int)swsRestraintType_e.swsRestraintTypeRoller, zFaces.ToArray(), null, out err);

        // loads in cylindrical components (radial, circumferential, axial) about the wheel axis, using the bore strip as reference
        int nf = 0;
        for (int k = 0; k < 6; k++)
        {
            double phi, thB, thH, rH; LockGeom(k, out phi, out thB, out thH, out rH);
            // on the wheel: roller pushes the bore outward and resists the wheel's CCW (locking) rotation
            double frW = Fn, fcW = -Ft;
            // on the hub: the opposite vector, re-expressed at the flat contact's angle
            double dl = thH - thB, frB = -frW, fcB = -fcW;
            double frH = frB * Math.Cos(dl) + fcB * Math.Sin(dl), fcH = -frB * Math.Sin(dl) + fcB * Math.Cos(dl);
            foreach (var job in new object[][] { new object[] { boreStrips[k], frW, fcW }, new object[] { hubStrips[k], frH, fcH } })
            {
                CWForce f = (CWForce)lr.AddForce((int)swsForceType_e.swsForceTypeForceOrMoment, new object[] { job[0] }, boreCyl, out err);
                if (f == null) { o.AppendLine("force err " + err); continue; }
                f.ForceBeginEdit();
                f.Unit = (int)swsForceUnit_e.swsForceUnitNOrNm;
                f.SetForceComponentValues2(true, true, false, (double)job[1], CircSign * (double)job[2], 0);
                if (f.ForceEndEdit() == 0) nf++;
            }
            if (k == 0) o.AppendLine(string.Format("roller 1 loads: wheel (r {0:F2}, c {1:F3}) N, hub (r {2:F2}, c {3:F3}) N", frW, fcW, frH, fcH));
        }
        o.AppendLine("loads applied: " + nf + " / 12");

        CWMesh mesh = (CWMesh)st.Mesh;
        mesh.MesherType = (int)swsMesherTypeNew_e.swsMesherType_BCB;
        mesh.Quality = (int)swsMeshQuality_e.swsMeshQualityHigh;
        mesh.Unit = (int)swsLinearUnit_e.swsLinearUnitMillimeters;
        var strips = new List<object>(); foreach (Face2 f in hubStrips) strips.Add(f); foreach (Face2 f in boreStrips) strips.Add(f);
        CWMeshControl mc = (CWMeshControl)mesh.ApplyMeshControl(strips.ToArray(), out err);
        if (mc != null) { mc.MeshControlBeginEdit(); mc.Units = 0; mc.ElementSize = stripMm; mc.MeshControlEndEdit(); }
        int me = st.CreateMesh((int)swsMeshQuality_e.swsMeshQualityHigh, globalMm, globalMm * 0.05);
        o.AppendLine(string.Format("mesh code {0}: {1} nodes, {2} elements", me, mesh.NodeCount, mesh.ElementCount));
        if (me != 0) return o.ToString();
        var t0 = DateTime.Now;
        int re = st.RunAnalysis();
        o.AppendLine(string.Format("run code {0} ({1:N0} s)", re, (DateTime.Now - t0).TotalSeconds));
        if (re == 0) { int se0 = 0; doc.Save3(1, ref se0, ref se0); }
        return o.ToString();
    }

    // Save shaded images of an assembly: isometric, and front view with the near (+Z) side plate hidden.
    public static string SaveImages(string asmPath, string isoPng, string frontPng)
    {
        SldWorks sw = Sw();
        int e = 0, w = 0;
        ModelDoc2 doc = sw.OpenDoc6(asmPath, (int)swDocumentTypes_e.swDocASSEMBLY, 0, "", ref e, ref w);
        if (doc == null) return "open failed " + e;
        sw.ActivateDoc3(doc.GetTitle(), false, 0, ref e);
        doc.ShowNamedView2("*Isometric", -1); doc.ViewZoomtofit2();
        int s1 = doc.SaveAs3(isoPng, 0, 1);
        // hide the side plate with the larger z (nearest the viewer in the front view)
        Component2 near = null; double zmax = -1e9;
        foreach (object o in (object[])((AssemblyDoc)doc).GetComponents(true))
        {
            var c = (Component2)o;
            if (!c.Name2.StartsWith("FW_SidePlate")) continue;
            double[] box = (double[])c.GetBox(false, false);
            if (box != null && box[5] > zmax) { zmax = box[5]; near = c; }
        }
        if (near != null) near.Visible = (int)swComponentVisibilityState_e.swComponentHidden;
        doc.ShowNamedView2("*Front", -1); doc.ViewZoomtofit2();
        int s2 = doc.SaveAs3(frontPng, 0, 1);
        if (near != null) near.Visible = (int)swComponentVisibilityState_e.swComponentVisible;
        return "images saved: iso " + s1 + ", front " + s2;
    }

    public static string Open(string path)
    {
        SldWorks sw = Sw();
        int e = 0, w = 0;
        ModelDoc2 doc = sw.OpenDoc6(path, (int)swDocumentTypes_e.swDocASSEMBLY, 0, "", ref e, ref w);
        if (doc == null) return "open failed " + e;
        sw.ActivateDoc3(doc.GetTitle(), false, 0, ref e);
        return "active: " + doc.GetPathName();
    }

    public static bool Slice = true, Nonlinear = false;
    public static int Steps = 10;
    public static double SpringN = 0.25;   // per-roller spring force on the slice (N); 5 N on a full 20 mm roller

    static CosmosWorks Cw(SldWorks sw)
    {
        object cb = sw.GetAddInObject("SldWorks.Simulation");
        if (cb == null) { sw.LoadAddIn(SimDll); cb = sw.GetAddInObject("SldWorks.Simulation"); }
        if (cb == null) throw new Exception("SOLIDWORKS Simulation add-in not available");
        return ((CwAddincallback)cb).CosmosWorks;
    }

    // Build, mesh and run a static study that turns the wheel OD by uMm (circumferential) with the hub fixed.
    static string stage = "";
    public static string Run(string studyName, double uMm, double globalMm, double rollerMm, double raceMm)
    {
        try { return RunInner(studyName, uMm, globalMm, rollerMm, raceMm); }
        catch (Exception ex) { return "FAILED at stage [" + stage + "]: " + ex.Message; }
    }
    static string RunInner(string studyName, double uMm, double globalMm, double rollerMm, double raceMm)
    {
        var o = new System.Text.StringBuilder();
        SldWorks sw = Sw();
        ModelDoc2 doc = (ModelDoc2)sw.ActiveDoc;
        var comps = Comps((AssemblyDoc)doc);

        stage = "---- find faces ----";
        // ---- find faces ----
        var hubFix = new List<object>(); var rampFaces = new List<object>();
        var rollFaces = new List<object>(); var bore = new List<object>(); Face2 od = null;
        var allBodies = new Dictionary<string, List<object>>();
        var zFaces = new List<object>();
        foreach (var kv in comps)
        {
            if (kv.Value.IsSuppressed()) continue;
            var fl = Faces(kv.Value);
            allBodies[kv.Key] = new List<object>(fl.ToArray());
            foreach (Face2 f in fl)
            {
                double r = CylR(f);
                double[] box = (double[])f.GetBox();
                double[] pz = PlaneN(f);
                if (pz != null && Math.Abs(pz[2]) > 0.9) zFaces.Add(f);
                if (kv.Key.StartsWith("FW_Hub") || kv.Key.StartsWith("FS_Hub"))
                {
                    if (Near(r, 0.006, 1e-5)) hubFix.Add(f);
                    double[] pn = PlaneN(f);
                    if (pn != null && Math.Abs(pn[2]) < 0.1)
                    {
                        bool dflat = Near(box[1], -0.005, 1e-4) && Near(box[4], -0.005, 1e-4) && Math.Abs(box[0]) < 0.004;
                        if (dflat) hubFix.Add(f); else rampFaces.Add(f);
                    }
                }
                else if (kv.Key.StartsWith("FW_Wheel") || kv.Key.StartsWith("FS_Wheel"))
                {
                    if (Near(r, 0.050, 1e-5)) od = f;
                    if (Near(r, 0.025, 1e-5)) bore.Add(f);
                }
                else if (kv.Key.StartsWith("FW_Roller") || kv.Key.StartsWith("FS_Roller"))
                {
                    if (Near(r, 0.003, 1e-5)) rollFaces.Add(f);
                }
            }
        }
        o.AppendLine(string.Format("faces: hubFix={0} ramps={1} rollers={2} bore={3} od={4}",
            hubFix.Count, rampFaces.Count, rollFaces.Count, bore.Count, od != null));
        if (od == null || hubFix.Count < 2 || rollFaces.Count != 6) { o.AppendLine("face search failed"); return o.ToString(); }

        stage = "---- study ----";
        // ---- study ----
        CosmosWorks cw = Cw(sw);
        CWModelDoc cwDoc = (CWModelDoc)cw.ActiveDoc;
        CWStudyManager sm = (CWStudyManager)cwDoc.StudyManager;
        int err = 0;
        int stype = Nonlinear ? (int)swsAnalysisStudyType_e.swsAnalysisStudyTypeNonlinear : (int)swsAnalysisStudyType_e.swsAnalysisStudyTypeStatic;
        CWStudy st = (CWStudy)sm.CreateNewStudy3(studyName, stype, (int)swsMeshType_e.swsMeshTypeSolid, out err);
        if (st == null) { o.AppendLine("CreateNewStudy3 err " + err); return o.ToString(); }

        stage = "materials";
        // materials (linear elastic: only E and nu matter for the solution)
        CWSolidManager solids = (CWSolidManager)st.SolidManager;
        for (int i = 0; i < solids.ComponentCount; i++)
        {
            CWSolidComponent sc = (CWSolidComponent)solids.GetComponentAt(i, out err);
            int r = solids.SetLibraryMaterialToAllBodiesByCompName(sc.ComponentName, "solidworks materials", Mat);
        }

        stage = "CWStaticStudyOptions so";
        if (Nonlinear)
        {
            CWNonLinearStudyOptions nl = (CWNonLinearStudyOptions)st.NonLinearStudyOptions;
            nl.SolverType = (int)swsSolverType_e.swsSolverTypeDirectSparse;
            nl.IterativeMethodType = (int)swsNonLinearOptionIterativeMethodType_e.swsNonLinearIterative_NewtonRaphson;
            nl.EndTime = 1; nl.FixedTimeIncrement = 1.0 / Steps;
            o.AppendLine("nonlinear: NR, increment mode " + nl.TimeIncrement + ", dt = " + nl.FixedTimeIncrement + ", end " + nl.EndTime
                + ", set code " + st.SetNonLinearStudyOptions(nl));
        }
        else
        {
            CWStaticStudyOptions so = (CWStaticStudyOptions)st.StaticStudyOptions;
            so.UseSoftSpring2 = true;
            so.IncludeGlobalFriction2 = true;
            so.FrictionCoefficient = Mu;
            so.SolverType = (int)swsSolverType_e.swsSolverTypeDirectSparse;
        }

        stage = "CWContactManager cm";
        CWContactManager cm = (CWContactManager)st.ContactManager;
        cm.SetGlobalContact((int)swsContactType_e.swsContactTypeStaticNoPenetration,
                            (int)swsMeshCompatibility_e.swsMeshCompatibiltyIncompatible);
        // SetGlobalContact alone leaves the study bonded in 2026; edit the global component contact directly.
        o.AppendLine("contact components: " + cm.ContactComponentCount);
        for (int i = 0; i < cm.ContactComponentCount; i++)
        {
            CWContactComponent cc = (CWContactComponent)cm.GetContactComponentAt(i);
            o.AppendLine(string.Format("  [{0}] {1}: type {2}, global {3}", i, cc.ContactName, cc.ContactComponentType, cc.GlobalContact2));
            cc.ContactComponentBeginEdit();
            cc.ContactComponentType = (int)swsContactType_e.swsContactTypeStaticNoPenetration;
            cc.IncludeFriction2 = true;
            cc.FrictionValue = 0.10;
            int ce = cc.ContactComponentEndEdit();
            o.AppendLine(string.Format("      -> type {0}, friction {1} {2}, end-edit code {3}", cc.ContactComponentType, cc.IncludeFriction2, cc.FrictionValue, ce));
        }
        // Local no-penetration + friction sets: each roller against the ramp flats and the wheel bore.
        var targets = new List<object>(rampFaces); targets.AddRange(bore);
        int made = 0;
        foreach (object rf in rollFaces)
        {
            int ctype = (int)swsContactType_e.swsContactTypeStaticNoPenetration;
            CWContactSet cs = (CWContactSet)cm.CreateContactSet(ctype, new object[] { rf }, targets.ToArray(), out err);
            if (cs == null)
            {
                ctype = (int)swsContactSetTypeStaticNonLinear_e.swsContactSetTypeStaticNonLinearNoPenetration;
                cs = (CWContactSet)cm.CreateContactSet(ctype, new object[] { rf }, targets.ToArray(), out err);
            }
            if (cs == null) { o.AppendLine("  contact set failed, err " + err); continue; }
            cs.ContactSetBeginEdit();
            cs.IncludeFriction2 = true;
            cs.FrictionValue = Mu;
            int ce2 = cs.ContactSetEndEdit();
            made++;
            if (made == 1) o.AppendLine(string.Format("  contact set: type {0}, friction {1} {2}, end-edit {3}", cs.ContactSetType, cs.IncludeFriction2, cs.FrictionValue, ce2));
        }
        o.AppendLine("  local contact sets created: " + made);

        stage = "CWLoadsAndRestraintsManager lr";
        CWLoadsAndRestraintsManager lr = (CWLoadsAndRestraintsManager)st.LoadsAndRestraintsManager;
        CWRestraint fix = (CWRestraint)lr.AddRestraint((int)swsRestraintType_e.swsRestraintTypeFixed, hubFix.ToArray(), null, out err);
        o.AppendLine("hub fixture err " + err);
        CWRestraint drive = (CWRestraint)lr.AddRestraint((int)swsRestraintType_e.swsRestraintTypeCylindricalFaces, new object[] { od }, null, out err);
        o.AppendLine("OD drive err " + err);
        drive.RestraintBeginEdit();
        drive.Unit = (int)swsLinearUnit_e.swsLinearUnitMillimeters;
        drive.SetTranslationComponentsValues2(false, true, true, 0.0, uMm, 0.0);   // radial free, circumferential = u, axial = 0
        int de = drive.RestraintEndEdit();
        o.AppendLine("OD drive edit " + de + ", rotation = " + uMm + " rad");
        // Roller springs: a small force on each roller toward the narrow end of its wedge, referenced to
        // the pocket's spring wall (whose outward normal points along the ramp toward the narrow end).
        // Without this preload the rollers start at zero contact pressure and friction cannot grip.
        if (SpringN != 0)
        {
            int nf = 0;
            foreach (object rfo in rollFaces)
            {
                Face2 rf = (Face2)rfo;
                double[] rb = (double[])rf.GetBox();
                double rcx = (rb[0] + rb[3]) / 2, rcy = (rb[1] + rb[4]) / 2;
                double phi = Math.Atan2(rcy, rcx) - 7.0 * Math.PI / 180;   // pocket angle (roller sits ~7 deg ahead)
                double tx = -Math.Sin(phi), ty = Math.Cos(phi);
                Face2 wall = null; double bestD = 1e9, sense = 1;
                foreach (object hf in rampFaces)
                {
                    double[] pn = PlaneN((Face2)hf);
                    double dot = pn[0] * tx + pn[1] * ty;
                    if (Math.Abs(dot) < 0.98) continue;
                    double[] hb = (double[])((Face2)hf).GetBox();
                    double dx = (hb[0] + hb[3]) / 2 - rcx, dy = (hb[1] + hb[4]) / 2 - rcy, dd = dx * dx + dy * dy;
                    // the force acts along the plane's surface normal, whose sense varies between pockets
                    if (dd < bestD) { bestD = dd; wall = (Face2)hf; sense = Math.Sign(dot); }
                }
                if (wall == null) { o.AppendLine("  no spring wall found for roller at " + rcx + "," + rcy); continue; }
                CWForce f = (CWForce)lr.AddForce((int)swsForceType_e.swsForceTypeForceOrMoment, new object[] { rf }, wall, out err);
                if (f == null) { o.AppendLine("  spring force err " + err); continue; }
                f.ForceBeginEdit();
                f.Unit = (int)swsForceUnit_e.swsForceUnitNOrNm;
                f.SetForceComponentValues2(false, false, true, 0, 0, SpringN * sense);
                int fe = f.ForceEndEdit();
                if (fe == 0) nf++; else o.AppendLine("  spring force end-edit " + fe);
            }
            o.AppendLine("roller spring forces applied: " + nf + " x " + SpringN + " N (slice)");
        }
        if (Slice)
        {
            CWRestraint ps = (CWRestraint)lr.AddRestraint((int)swsRestraintType_e.swsRestraintTypeRoller, zFaces.ToArray(), null, out err);
            o.AppendLine("plane-strain roller/slider on " + zFaces.Count + " flat faces, err " + err);
        }

        stage = "---- mesh ----";
        // ---- mesh ----
        CWMesh mesh = (CWMesh)st.Mesh;
        mesh.MesherType = (int)swsMesherTypeNew_e.swsMesherType_BCB;
        mesh.Quality = (int)swsMeshQuality_e.swsMeshQualityHigh;
        mesh.Unit = (int)swsLinearUnit_e.swsLinearUnitMillimeters;
        CWMeshControl mc1 = (CWMeshControl)mesh.ApplyMeshControl(rollFaces.ToArray(), out err);
        if (mc1 != null) { mc1.MeshControlBeginEdit(); mc1.Units = 0; mc1.ElementSize = rollerMm; mc1.MeshControlEndEdit(); }
        var raceList = new List<object>(rampFaces); raceList.AddRange(bore);
        CWMeshControl mc2 = (CWMeshControl)mesh.ApplyMeshControl(raceList.ToArray(), out err);
        if (mc2 != null) { mc2.MeshControlBeginEdit(); mc2.Units = 0; mc2.ElementSize = raceMm; mc2.MeshControlEndEdit(); }
        int me = st.CreateMesh((int)swsMeshQuality_e.swsMeshQualityHigh, globalMm, globalMm * 0.05);
        o.AppendLine(string.Format("mesh code {0}: {1} nodes, {2} elements", me, mesh.NodeCount, mesh.ElementCount));
        if (me != 0) return o.ToString();

        stage = "---- run ----";
        // ---- run ----
        var t0 = DateTime.Now;
        int re = st.RunAnalysis();
        o.AppendLine(string.Format("run code {0} ({1:N0} s)", re, (DateTime.Now - t0).TotalSeconds));
        if (re != 0) return o.ToString();
        int se0 = 0; doc.Save3(1, ref se0, ref se0);
        return o.ToString();   // results are read by Analyze()
    }

    // Read results of an already-solved study by name.
    // Roller centres (mm) for classifying nodes by part; set from PowerShell.
    public static double Mu = 0.10;
    public static double[] RollerX = new double[0], RollerY = new double[0];

    static string PartOf(double xm, double ym)
    {
        double x = xm * 1000, y = ym * 1000, r = Math.Sqrt(x * x + y * y);
        for (int i = 0; i < RollerX.Length; i++)
        {
            double dx = x - RollerX[i], dy = y - RollerY[i];
            if (dx * dx + dy * dy < 3.02 * 3.02) return "Roller";
        }
        return r < (Rland + RaceR) / 2 ? "Hub" : "Wheel";
    }

    // Torque from nodal reactions + peak von Mises / P3 per part, using node coordinates.
    public static string Analyze(string studyName)
    {
        var o = new System.Text.StringBuilder();
        SldWorks sw = Sw();
        CosmosWorks cw = Cw(sw);
        CWModelDoc cwDoc = (CWModelDoc)cw.ActiveDoc;
        CWStudyManager sm = (CWStudyManager)cwDoc.StudyManager;
        CWStudy st = null;
        for (int i = 0; i < sm.StudyCount; i++)
        {
            CWStudy s = (CWStudy)sm.GetStudy(i);
            if (s != null && s.Name == studyName) { st = s; sm.ActiveStudy = i; }
        }
        if (st == null) return "study not found";
        CWResults res = st.Results as CWResults;
        if (res == null) return "no results (study did not solve)";
        CWMesh mesh = (CWMesh)st.Mesh;
        int err = 0;

        // node coordinates
        Array na = (Array)mesh.GetNodes();
        int stride = 4;
        var X = new Dictionary<int, double[]>();
        for (int i = 0; i + stride - 1 < na.Length; i += stride)
            X[Convert.ToInt32(na.GetValue(i))] = new double[] { Convert.ToDouble(na.GetValue(i + 1)), Convert.ToDouble(na.GetValue(i + 2)), Convert.ToDouble(na.GetValue(i + 3)) };
        o.AppendLine("nodes read: " + X.Count + " (array length " + na.Length + ")");

        // reactions: [node Fx Fy Fz Fres Mx My Mz Mres] per node, for every solution step
        int nSteps = Math.Max(1, res.GetMaximumAvailableSteps());
        o.AppendLine("steps available: " + nSteps + "  (torque below is for the slice; x Scale for the full roller length)");
        o.AppendLine("step, wheel_torque_Nm, hub_torque_Nm, full_length_torque_Nm");
        for (int stp = 1; stp <= nSteps; stp++)
        {
            Array ra = (Array)res.GetReactionForcesAndMoments(stp, null, 0, out err);
            if (ra == null) { o.AppendLine(stp + ", no reactions (err " + err + ")"); continue; }
            double tWheel = 0, tHub = 0;
            for (int i = 0; i + 8 < ra.Length; i += 9)
            {
                int n = Convert.ToInt32(ra.GetValue(i));
                double fx = Convert.ToDouble(ra.GetValue(i + 1)), fy = Convert.ToDouble(ra.GetValue(i + 2));
                if (fx == 0 && fy == 0) continue;
                double[] p; if (!X.TryGetValue(n, out p)) continue;
                double r = Math.Sqrt(p[0] * p[0] + p[1] * p[1]);
                double mz = p[0] * fy - p[1] * fx;
                if (r > 0.045) tWheel += mz; else if (r < 0.007) tHub += mz;
            }
            o.AppendLine(string.Format("{0}, {1:G5}, {2:G5}, {3:G5}", stp, tWheel, tHub, tWheel * Scale));
        }
        int last = nSteps;

        if (LockedReport)
        {
            // bulk stress: peak von Mises more than 1 mm from every contact strip and outside the hub's fixed bore
            Array sb = (Array)res.GetStress(0, last, null, 3, out err);
            var pts = new List<double[]>();
            for (int k = 0; k < 6; k++)
            {
                double phi, thB, thH, rH; LockGeom(k, out phi, out thB, out thH, out rH);
                pts.Add(new double[] { RaceR * Math.Cos(thB), RaceR * Math.Sin(thB) });
                pts.Add(new double[] { rH * Math.Cos(thH), rH * Math.Sin(thH) });
            }
            double[] bestHub = { 0, 0, 0 }, bestWheel = { 0, 0, 0 };
            for (int i = 0; sb != null && i + 11 < sb.Length; i += 12)
            {
                double[] p; if (!X.TryGetValue(Convert.ToInt32(sb.GetValue(i)), out p)) continue;
                double x = p[0] * 1000, y = p[1] * 1000, r = Math.Sqrt(x * x + y * y);
                if (r < 7.0) continue;
                bool near = false;
                foreach (var q in pts) if ((x - q[0]) * (x - q[0]) + (y - q[1]) * (y - q[1]) < 1.0) { near = true; break; }
                if (near) continue;
                double v = Convert.ToDouble(sb.GetValue(i + 10));
                double[] best = r < (Rland + RaceR) / 2 ? bestHub : bestWheel;
                if (v > best[0]) { best[0] = v; best[1] = r; best[2] = Math.Atan2(y, x) * 180 / Math.PI; }
            }
            o.AppendLine(string.Format("Bulk peak von Mises (>1 mm from contacts, r > 7 mm): hub {0:N0} MPa at r={1:N2} mm ang={2:N1}; wheel {3:N0} MPa at r={4:N2} mm ang={5:N1}",
                bestHub[0], bestHub[1], bestHub[2], bestWheel[0], bestWheel[1], bestWheel[2]));
        }

        // Nodal stresses at the last step. GetStress(0 = nodal, step, null, 3 = MPa) returns 12 values per node:
        // [node, SX, SY, SZ, TXY, TXZ, TYZ, P1, P2, P3, VON, INT].
        Array sa = (Array)res.GetStress(0, last, null, 3, out err);
        int sStride = 12;
        o.AppendLine("stress records: " + (sa == null ? 0 : sa.Length / sStride) + " (nodes " + X.Count + ")");
        foreach (int comp in new int[] { 10, 9 })
        {
            if (sa == null) break;
            var best = new Dictionary<string, double[]>();
            for (int i = 0; i + sStride - 1 < sa.Length; i += sStride)
            {
                int n = Convert.ToInt32(sa.GetValue(i)); double v = Convert.ToDouble(sa.GetValue(i + comp));
                double[] p; if (!X.TryGetValue(n, out p)) continue;
                string part = PartOf(p[0], p[1]);
                double key = comp == 10 ? v : -v;   // max vM, most negative P3
                double[] b;
                if (!best.TryGetValue(part, out b) || key > b[0]) best[part] = new double[] { key, v, n, p[0], p[1], p[2] };
            }
            o.AppendLine((comp == 10 ? "Peak von Mises" : "Peak compressive P3") + " by part (MPa):");
            foreach (var kv in best)
            {
                double[] b = kv.Value;
                o.AppendLine(string.Format("  {0,-6} {1,9:N0} MPa at r={2:N2} mm, ang={3:N1} deg, z={4:N2} mm",
                    kv.Key, b[1], Math.Sqrt(b[3] * b[3] + b[4] * b[4]) * 1000, Math.Atan2(b[4], b[3]) * 180 / Math.PI, b[5] * 1000));
            }
        }
        // Displacements: [node, UX, UY, UZ, URES] in mm. Report max per part, and the rotation of each roller centre.
        Array da = (Array)res.GetTranslationalDisplacement(last, null, 0, out err);
        if (da != null)
        {
            var bestU = new Dictionary<string, double[]>();
            for (int i = 0; i + 4 < da.Length; i += 5)
            {
                int n = Convert.ToInt32(da.GetValue(i)); double u = Convert.ToDouble(da.GetValue(i + 4));
                double[] p; if (!X.TryGetValue(n, out p)) continue;
                string part = PartOf(p[0], p[1]);
                double[] b;
                if (!bestU.TryGetValue(part, out b) || u > b[0]) bestU[part] = new double[] { u, p[0], p[1], Convert.ToDouble(da.GetValue(i + 1)), Convert.ToDouble(da.GetValue(i + 2)) };
            }
            // mean slide of each roller along its ramp (+ = toward the narrow end), from its nodes' displacements
            var sum = new double[RollerX.Length]; var cnt = new int[RollerX.Length];
            for (int i = 0; i + 4 < da.Length; i += 5)
            {
                double[] p; if (!X.TryGetValue(Convert.ToInt32(da.GetValue(i)), out p)) continue;
                double x = p[0] * 1000, y = p[1] * 1000;
                for (int k = 0; k < RollerX.Length; k++)
                {
                    double dx = x - RollerX[k], dy = y - RollerY[k];
                    if (dx * dx + dy * dy > 2.9 * 2.9) continue;
                    double phi = (90 + 60.0 * k) * Math.PI / 180;
                    sum[k] += -Math.Sin(phi) * Convert.ToDouble(da.GetValue(i + 1)) + Math.Cos(phi) * Convert.ToDouble(da.GetValue(i + 2));
                    cnt[k]++;
                }
            }
            if (LockedReport)
            {
                // mean normal displacement of the contact strips: wheel bore (radial, + outward) and hub flat (along -n, + = away from the roller)
                double b = HalfWidth / 1000;
                var sW = new double[6]; var cW = new int[6]; var sH = new double[6]; var cH = new int[6];
                for (int i = 0; i + 4 < da.Length; i += 5)
                {
                    double[] p; if (!X.TryGetValue(Convert.ToInt32(da.GetValue(i)), out p)) continue;
                    double ux = Convert.ToDouble(da.GetValue(i + 1)), uy = Convert.ToDouble(da.GetValue(i + 2));
                    double r = Math.Sqrt(p[0] * p[0] + p[1] * p[1]), ang = Math.Atan2(p[1], p[0]);
                    for (int k = 0; k < 6; k++)
                    {
                        double phi, thB, thH, rH; LockGeom(k, out phi, out thB, out thH, out rH);
                        double dA = Math.IEEERemainder(ang - thB, 2 * Math.PI);
                        if (Math.Abs(r - RaceR / 1000) < 2e-5 && Math.Abs(dA) * RaceR / 1000 <= b * 1.001)
                        { sW[k] += ux * Math.Cos(ang) + uy * Math.Sin(ang); cW[k]++; }
                        double nx = Math.Cos(phi), ny = Math.Sin(phi), tx = -Math.Sin(phi), ty = Math.Cos(phi);
                        double hn = p[0] * nx + p[1] * ny - (RaceR - RollR) * Math.Cos(AlphaDeg * Math.PI / 180) / 1000 + RollR / 1000;
                        double hs = p[0] * tx + p[1] * ty - (RaceR - RollR) * Math.Sin(AlphaDeg * Math.PI / 180) / 1000;
                        if (Math.Abs(hn) < 2e-5 && Math.Abs(hs) <= b * 1.001) { sH[k] += -(ux * nx + uy * ny); cH[k]++; }
                    }
                }
                var lw = new List<string>(); var lh = new List<string>();
                double tot = 0;
                for (int k = 0; k < 6; k++)
                {
                    double w = cW[k] > 0 ? 1000 * sW[k] / cW[k] : double.NaN, h = cH[k] > 0 ? 1000 * sH[k] / cH[k] : double.NaN;
                    lw.Add(w.ToString("F3") + " (" + cW[k] + ")"); lh.Add(h.ToString("F3") + " (" + cH[k] + ")"); tot += (w + h) / 6;
                }
                o.AppendLine("Wheel bore strip, mean radial disp um (nodes): " + string.Join(", ", lw.ToArray()));
                o.AppendLine("Hub flat strip, mean disp away from roller um (nodes): " + string.Join(", ", lh.ToArray()));
                o.AppendLine("Mean race opening per roller (wheel + hub), um: " + tot.ToString("F3"));
            }
            var sl = new List<string>();
            for (int k = 0; k < RollerX.Length; k++) sl.Add(cnt[k] == 0 ? "n/a" : (1000 * sum[k] / cnt[k]).ToString("F2"));
            o.AppendLine("Roller slide along ramp, um (+ = toward narrow end): " + string.Join(", ", sl.ToArray()));
            o.AppendLine("Max displacement by part (mm):");
            foreach (var kv in bestU)
                o.AppendLine(string.Format("  {0,-6} {1:G4} mm (ux {3:G3}, uy {4:G3}) at r={2:N2} mm, ang={5:N1} deg", kv.Key, kv.Value[0],
                    Math.Sqrt(kv.Value[1] * kv.Value[1] + kv.Value[2] * kv.Value[2]) * 1000, kv.Value[3], kv.Value[4], Math.Atan2(kv.Value[2], kv.Value[1]) * 180 / Math.PI));
        }
        return o.ToString();
    }
    public static double Scale = 20.0;   // roller length / slice thickness

    // Write nodal results of a just-solved study to CSV: node, x, y, z (mm), ux, uy (um), von Mises, P1, P3 (MPa).
    public static string ExportCsv(string studyName, string path)
    {
        CWModelDoc cwDoc = (CWModelDoc)Cw(Sw()).ActiveDoc;
        CWStudyManager sm = (CWStudyManager)cwDoc.StudyManager;
        CWStudy st = null;
        for (int i = 0; i < sm.StudyCount; i++) { CWStudy s = (CWStudy)sm.GetStudy(i); if (s != null && s.Name == studyName) { st = s; sm.ActiveStudy = i; } }
        if (st == null) return "study not found";
        CWResults res = (CWResults)st.Results; int err;
        Array na = (Array)((CWMesh)st.Mesh).GetNodes();
        Array sa = (Array)res.GetStress(0, 1, null, 3, out err);
        Array da = (Array)res.GetTranslationalDisplacement(1, null, 0, out err);
        var S = new Dictionary<int, int>(); for (int i = 0; i + 11 < sa.Length; i += 12) S[Convert.ToInt32(sa.GetValue(i))] = i;
        var D = new Dictionary<int, int>(); for (int i = 0; i + 4 < da.Length; i += 5) D[Convert.ToInt32(da.GetValue(i))] = i;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        using (var w = new System.IO.StreamWriter(path))
        {
            w.WriteLine("node,x_mm,y_mm,z_mm,ux_um,uy_um,vm_MPa,p1_MPa,p3_MPa");
            for (int i = 0; i + 3 < na.Length; i += 4)
            {
                int n = Convert.ToInt32(na.GetValue(i)); int si, di;
                if (!S.TryGetValue(n, out si) || !D.TryGetValue(n, out di)) continue;
                w.WriteLine(string.Format(inv, "{0},{1:F5},{2:F5},{3:F5},{4:G6},{5:G6},{6:G6},{7:G6},{8:G6}", n,
                    Convert.ToDouble(na.GetValue(i + 1)) * 1000, Convert.ToDouble(na.GetValue(i + 2)) * 1000, Convert.ToDouble(na.GetValue(i + 3)) * 1000,
                    Convert.ToDouble(da.GetValue(di + 1)) * 1000, Convert.ToDouble(da.GetValue(di + 2)) * 1000,
                    Convert.ToDouble(sa.GetValue(si + 10)), Convert.ToDouble(sa.GetValue(si + 7)), Convert.ToDouble(sa.GetValue(si + 9))));
            }
        }
        return "wrote " + path;
    }

    // Print the raw shape of the result arrays, to check their layout.
    public static string Probe(string studyName)
    {
        var o = new System.Text.StringBuilder();
        CWModelDoc cwDoc = (CWModelDoc)Cw(Sw()).ActiveDoc;
        CWStudyManager sm = (CWStudyManager)cwDoc.StudyManager;
        CWStudy st = null;
        for (int i = 0; i < sm.StudyCount; i++) { CWStudy s = (CWStudy)sm.GetStudy(i); if (s != null && s.Name == studyName) st = s; }
        if (st == null) return "study not found";
        CWResults res = (CWResults)st.Results; int err;
        CWMesh mesh = (CWMesh)st.Mesh;
        o.AppendLine("mesh nodes " + mesh.NodeCount);
        Array sa = (Array)res.GetStress(9, 1, null, 3, out err);
        o.AppendLine("GetStress vM length " + sa.Length + " err " + err + ": " + Head(sa, 16));
        Array na = (Array)mesh.GetNodes();
        o.AppendLine("GetNodes length " + na.Length + ": " + Head(na, 12));
        Try(o, "MinMax vM [node min node max]", delegate { return res.GetMinMaxStress(9, 0, 1, null, 3, out err); });
        Try(o, "MinMax URES", delegate { return res.GetMinMaxDisplacement(3, 1, null, 0, out err); });
        Array da = (Array)res.GetTranslationalDisplacement(1, null, 0, out err);
        o.AppendLine("GetTranslationalDisplacement length " + (da == null ? 0 : da.Length) + ": " + Head(da, 16));
        return o.ToString();
    }
    static string Head(Array a, int n)
    {
        if (a == null) return "null";
        var s = new List<string>();
        for (int i = 0; i < Math.Min(n, a.Length); i++) s.Add(Convert.ToDouble(a.GetValue(i)).ToString("G5"));
        return string.Join(" ", s.ToArray());
    }

    // Save each default result plot of a study as PNG images (front + isometric views).
    public static string ExportPlots(string studyName, string outDir, string prefix)
    {
        var o = new System.Text.StringBuilder();
        SldWorks sw = Sw();
        ModelDoc2 doc = (ModelDoc2)sw.ActiveDoc;
        CosmosWorks cw = Cw(sw);
        CWModelDoc cwDoc = (CWModelDoc)cw.ActiveDoc;
        CWStudyManager sm = (CWStudyManager)cwDoc.StudyManager;
        CWStudy st = null;
        for (int i = 0; i < sm.StudyCount; i++)
        {
            CWStudy s = (CWStudy)sm.GetStudy(i);
            if (s != null && s.Name == studyName) { st = s; sm.ActiveStudy = i; }
        }
        if (st == null) return "study not found";
        CWResults res = (CWResults)st.Results;
        object names = res.GetPlotNames();
        if (names == null) return "no plots";
        foreach (object n in (Array)names)
        {
            string name = n.ToString();
            bool ok = res.ActivatePlot(name);
            foreach (string view in new string[] { "*Front", "*Isometric" })
            {
                doc.ShowNamedView2(view, -1);
                doc.ViewZoomtofit2();
                string path = System.IO.Path.Combine(outDir, prefix + "_" + name + "_" + view.Trim('*').ToLower() + ".png");
                int e = doc.SaveAs3(path, 0, 1);
                o.AppendLine(string.Format("{0} ({1}) -> {2} code {3}", name, ok, path, e));
            }
        }
        return o.ToString();
    }

    public static int[] NodesOfInterest = new int[0];
    public static string ReadResults(string studyName)
    {
        var o = new System.Text.StringBuilder();
        SldWorks sw = Sw();
        ModelDoc2 doc = (ModelDoc2)sw.ActiveDoc;
        var comps = Comps((AssemblyDoc)doc);
        Face2 od = null; var hubFix = new List<object>();
        var bodies = new Dictionary<string, List<object>>();
        foreach (var kv in comps)
        {
            if (kv.Value.IsSuppressed()) continue;
            var fl = Faces(kv.Value);
            bodies[kv.Key] = new List<object>(fl.ToArray());
            foreach (Face2 f in fl)
            {
                double r = CylR(f);
                if (kv.Key.StartsWith("FW_Wheel") && Near(r, 0.050, 1e-5)) od = f;
                if (kv.Key.StartsWith("FW_Hub") && Near(r, 0.006, 1e-5)) hubFix.Add(f);
            }
        }
        CosmosWorks cw = Cw(sw);
        CWModelDoc cwDoc = (CWModelDoc)cw.ActiveDoc;
        CWStudyManager sm = (CWStudyManager)cwDoc.StudyManager;
        CWStudy st = null;
        for (int i = 0; i < sm.StudyCount; i++)
        {
            CWStudy s = (CWStudy)sm.GetStudy(i);
            if (s != null && s.Name == studyName) { st = s; sm.ActiveStudy = i; }
        }
        if (st == null) return "study not found";
        int err = 0;
        object resObj = st.Results;
        o.AppendLine("results object: " + (resObj == null ? "null" : "ok"));
        CWResults res = resObj as CWResults;
        if (res == null) return o.ToString() + "results not available";
        Try(o, "OD reaction [Fx Fy Fz Fres Mx My Mz Mres] (N, N.m)", delegate { return res.GetReactionForcesAndMoments(1, W(new object[] { od }), 0, out err); });
        Try(o, "Reaction (null sel)", delegate { return res.GetReactionForcesAndMoments(1, null, 0, out err); });
        Try(o, "Reaction OD (plain)", delegate { return res.GetReactionForcesAndMoments(1, (object)new Face2[] { od }, 0, out err); });
        Try(o, "von Mises all [node min node max] MPa", delegate { return res.GetMinMaxStress(9, 0, 1, null, 3, out err); });
        foreach (var kv in bodies)
        {
            var arr = kv.Value.ToArray();
            Try(o, "  vM " + kv.Key, delegate { return res.GetMinMaxStress(9, 0, 1, W(arr), 3, out err); });
        }
        Try(o, "P3 [node min node max] MPa", delegate { return res.GetMinMaxStress(8, 0, 1, null, 3, out err); });
        Try(o, "URES [node min node max] mm", delegate { return res.GetMinMaxDisplacement(3, 1, null, 0, out err); });
        CWMesh mesh = (CWMesh)st.Mesh;
        o.AppendLine("mesh nodes " + mesh.NodeCount + " elements " + mesh.ElementCount);
        foreach (int n in NodesOfInterest)
        {
            double x = 0, y = 0, z = 0;
            int e2 = mesh.GetNodeLocation(n, out x, out y, out z);
            o.AppendLine(string.Format("  node {0}: r={1:N2} mm, ang={2:N1} deg, z={3:N2} mm (x={4:N2}, y={5:N2})", n,
                Math.Sqrt(x * x + y * y) * 1000, Math.Atan2(y, x) * 180 / Math.PI, z * 1000, x * 1000, y * 1000));
        }
        return o.ToString();
    }

    static object[] W(object[] a) { var r = new object[a.Length]; for (int i = 0; i < a.Length; i++) r[i] = new DispatchWrapper(a[i]); return r; }
    delegate object Getter();
    static void Try(System.Text.StringBuilder o, string label, Getter g)
    {
        try { o.AppendLine(label + ": " + Fmt(g())); }
        catch (Exception ex) { o.AppendLine(label + ": ERROR " + ex.Message); }
    }

    static string Fmt(object a)
    {
        if (a == null) return "null";
        if (!(a is Array)) return "(" + a.GetType().Name + ") " + a.ToString();
        var s = new List<string>();
        foreach (object x in (Array)a) s.Add(Convert.ToDouble(x).ToString("G5"));
        return string.Join(" ", s.ToArray());
    }
}




