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

    static SldWorks Sw() { return (SldWorks)Marshal.GetActiveObject("SldWorks.Application"); }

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
        foreach (var kv in comps)
        {
            if (kv.Value.IsSuppressed()) continue;
            var fl = Faces(kv.Value);
            allBodies[kv.Key] = new List<object>(fl.ToArray());
            foreach (Face2 f in fl)
            {
                double r = CylR(f);
                double[] box = (double[])f.GetBox();
                if (kv.Key.StartsWith("FW_Hub"))
                {
                    if (Near(r, 0.006, 1e-5)) hubFix.Add(f);
                    double[] pn = PlaneN(f);
                    if (pn != null && Math.Abs(pn[2]) < 0.1)
                    {
                        bool dflat = Near(box[1], -0.005, 1e-4) && Near(box[4], -0.005, 1e-4) && Math.Abs(box[0]) < 0.004;
                        if (dflat) hubFix.Add(f); else rampFaces.Add(f);
                    }
                }
                else if (kv.Key.StartsWith("FW_Wheel"))
                {
                    if (Near(r, 0.050, 1e-5)) od = f;
                    if (Near(r, 0.025, 1e-5)) bore.Add(f);
                }
                else if (kv.Key.StartsWith("FW_Roller"))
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
        CWStudy st = (CWStudy)sm.CreateNewStudy3(studyName, (int)swsAnalysisStudyType_e.swsAnalysisStudyTypeStatic,
                                                 (int)swsMeshType_e.swsMeshTypeSolid, out err);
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
        CWStaticStudyOptions so = (CWStaticStudyOptions)st.StaticStudyOptions;
        so.UseSoftSpring2 = true;
        so.IncludeGlobalFriction2 = true;
        so.FrictionCoefficient = 0.10;
        so.SolverType = (int)swsSolverType_e.swsSolverTypeDirectSparse;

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
        o.AppendLine("OD drive edit " + de + ", u = " + uMm + " mm");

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
        CWResults res = (CWResults)st.Results;
        CWMesh mesh = (CWMesh)st.Mesh;
        int err = 0;

        // node coordinates
        Array na = (Array)mesh.GetNodes();
        int stride = 4;
        var X = new Dictionary<int, double[]>();
        for (int i = 0; i + stride - 1 < na.Length; i += stride)
            X[Convert.ToInt32(na.GetValue(i))] = new double[] { Convert.ToDouble(na.GetValue(i + 1)), Convert.ToDouble(na.GetValue(i + 2)), Convert.ToDouble(na.GetValue(i + 3)) };
        o.AppendLine("nodes read: " + X.Count + " (array length " + na.Length + ")");

        // reactions: [node Fx Fy Fz Fres Mx My Mz Mres] per node
        Array ra = (Array)res.GetReactionForcesAndMoments(1, null, 0, out err);
        double tWheel = 0, tHub = 0; int nW = 0, nH = 0;
        for (int i = 0; i + 8 < ra.Length; i += 9)
        {
            int n = Convert.ToInt32(ra.GetValue(i));
            double fx = Convert.ToDouble(ra.GetValue(i + 1)), fy = Convert.ToDouble(ra.GetValue(i + 2));
            if (fx == 0 && fy == 0) continue;
            double[] p; if (!X.TryGetValue(n, out p)) continue;
            double r = Math.Sqrt(p[0] * p[0] + p[1] * p[1]);
            double mz = p[0] * fy - p[1] * fx;
            if (r > 0.045) { tWheel += mz; nW++; } else if (r < 0.007) { tHub += mz; nH++; }
        }
        o.AppendLine(string.Format("Torque reaction: wheel OD {0:N2} N.m ({1} nodes), hub bore {2:N2} N.m ({3} nodes)", tWheel, nW, tHub, nH));

        // nodal stresses
        foreach (int comp in new int[] { 9, 8 })
        {
            Array sa = (Array)res.GetStress(comp, 1, null, 3, out err);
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
        Array ua = (Array)res.GetMinMaxDisplacement(3, 1, null, 0, out err);
        o.AppendLine("Max resultant displacement: " + Convert.ToDouble(ua.GetValue(3)).ToString("G4") + " mm");
        return o.ToString();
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




