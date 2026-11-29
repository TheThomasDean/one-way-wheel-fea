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

    public static string BuildSlice(string outDir, double t)
    {
        SldWorks sw = Sw();
        System.IO.Directory.CreateDirectory(outDir);
        string tplPart = sw.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swDefaultTemplatePart);
        string tplAsm = sw.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swDefaultTemplateAssembly);
        double R = 25.0, r = 3.0, al = 7.0 * Math.PI / 180, Rl = 24.9, sWall = -4.7, Rw = 50.0, bore = 6.0, dflat = 5.0;
        int N = 6;
        double d = (R - r) * Math.Cos(al) - r, s = (R - r) * Math.Sin(al), Rout = R + 1.0;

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
        return "slice built: " + ap + " (t = " + t + " mm)";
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
                Face2 wall = null; double bestD = 1e9;
                foreach (object hf in rampFaces)
                {
                    double[] pn = PlaneN((Face2)hf);
                    if (Math.Abs(pn[0] * tx + pn[1] * ty) < 0.98) continue;
                    double[] hb = (double[])((Face2)hf).GetBox();
                    double dx = (hb[0] + hb[3]) / 2 - rcx, dy = (hb[1] + hb[4]) / 2 - rcy, dd = dx * dx + dy * dy;
                    if (dd < bestD) { bestD = dd; wall = (Face2)hf; }
                }
                if (wall == null) { o.AppendLine("  no spring wall found for roller at " + rcx + "," + rcy); continue; }
                CWForce f = (CWForce)lr.AddForce((int)swsForceType_e.swsForceTypeForceOrMoment, new object[] { rf }, wall, out err);
                if (f == null) { o.AppendLine("  spring force err " + err); continue; }
                f.ForceBeginEdit();
                f.Unit = (int)swsForceUnit_e.swsForceUnitNOrNm;
                f.SetForceComponentValues2(false, false, true, 0, 0, SpringN);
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
        return r < 24.95 ? "Hub" : "Wheel";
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

        // nodal stresses at the last step
        foreach (int comp in new int[] { 9, 8 })
        {
            Array sa = (Array)res.GetStress(comp, last, null, 3, out err);
            if (sa == null) { o.AppendLine("stress comp " + comp + " unavailable"); continue; }
            var best = new Dictionary<string, double[]>();
            int sStride = sa.Length % 2 == 0 ? 2 : 1;
            for (int i = 0; i + 1 < sa.Length; i += 2)
            {
                int n = Convert.ToInt32(sa.GetValue(i)); double v = Convert.ToDouble(sa.GetValue(i + 1));
                double[] p; if (!X.TryGetValue(n, out p)) continue;
                string part = PartOf(p[0], p[1]);
                double key = comp == 9 ? v : -v;   // max vM, most negative P3
                double[] b;
                if (!best.TryGetValue(part, out b) || key > b[0]) best[part] = new double[] { key, v, n, p[0], p[1], p[2] };
            }
            o.AppendLine((comp == 9 ? "Peak von Mises" : "Peak compressive P3") + " by part (MPa):");
            foreach (var kv in best)
            {
                double[] b = kv.Value;
                o.AppendLine(string.Format("  {0,-6} {1,9:N0} MPa at r={2:N2} mm, ang={3:N1} deg, z={4:N2} mm",
                    kv.Key, b[1], Math.Sqrt(b[3] * b[3] + b[4] * b[4]) * 1000, Math.Atan2(b[4], b[3]) * 180 / Math.PI, b[5] * 1000));
            }
        }
        Array ua = (Array)res.GetMinMaxDisplacement(3, last, null, 0, out err);
        if (ua != null) o.AppendLine("Max resultant displacement: " + Convert.ToDouble(ua.GetValue(3)).ToString("G4") + " mm");
        return o.ToString();
    }
    public static double Scale = 20.0;   // roller length / slice thickness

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




