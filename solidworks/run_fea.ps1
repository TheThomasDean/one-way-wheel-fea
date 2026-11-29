# Launcher for the freewheel lock FEA. All logic lives in FwFea.cs (SOLIDWORKS Simulation API, C# 5).
# Usage (plane-strain slice model, the default):
#   powershell -ExecutionPolicy Bypass -File run_fea.ps1 -Step build              # build the 1 mm slice assembly
#   powershell -ExecutionPolicy Bypass -File run_fea.ps1 -Step run -Study Lock -U 0.0015
#   powershell -ExecutionPolicy Bypass -File run_fea.ps1 -Step run -Study Lock_NL -U 0.0015 -Nonlinear
#   powershell -ExecutionPolicy Bypass -File run_fea.ps1 -Step plots -Study Lock_NL
# -U is the wheel-OD rotation in RADIANS (SOLIDWORKS reads the circumferential component of a
# cylindrical-face fixture as an angle). +U turns the wheel counter-clockwise = the locking direction.
param(
    [string]$Step = "run",
    [string]$Study = "Lock",
    [double]$U = 0.0015,
    [double]$GlobalMm = 2.0,
    [double]$RollerMm = 0.4,
    [double]$RaceMm = 0.5,
    [double]$Mu = 0.10,
    [double]$T = 1.0,            # slice thickness (mm)
    [switch]$Nonlinear,
    [int]$Steps = 10,
    [double]$Spring = 0.25,      # roller spring force per roller on the slice (N); negative flips direction
    [double]$Gap = 0.010,        # starting roller-to-bore clearance (mm)
    [string]$Dir = "$env:TEMP\OneWaySlice2",
    [double]$Torque = 20.0,      # locked-state model: wheel torque (N.m, full 20 mm rollers)
    [double]$StripMm = 0.03,     # locked-state model: element size on the 0.12 mm contact strips
    [string]$Rev = "B",          # design revision for the locked-state model (A: Ø50 bore / Ø6 rollers, B: Ø60 / Ø8)
    [string]$Csv = "",
    [string]$Asm = "", [string]$IsoPng = "", [string]$FrontPng = "",   # -Step images           # locked-state model: write nodal results to this CSV after the run
    [double]$CircSign = -1,      # SOLIDWORKS's circumferential direction on the bore reference is clockwise
    [string]$LockDir = "$env:TEMP\OneWayLocked2"
)
$api = "C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\api\redist"
$refs = "SolidWorks.Interop.sldworks.dll", "SolidWorks.Interop.swconst.dll", "SolidWorks.Interop.cosworks.dll" | ForEach-Object { Join-Path $api $_ }
$refs | ForEach-Object { [Reflection.Assembly]::LoadFrom($_) | Out-Null }
Add-Type -Path (Join-Path $PSScriptRoot "FwFea.cs"), (Join-Path $PSScriptRoot "Concepts.cs") -ReferencedAssemblies $refs -WarningAction SilentlyContinue

# roller centres (mm) for classifying result nodes by part
$d = 18.836; $s = [math]::Sqrt([math]::Pow(22 - $Gap, 2) - [math]::Pow($d + 3, 2)); $xs = @(); $ys = @()
[FwFea]::StartGap = $Gap
for ($k = 0; $k -lt 6; $k++) {
    $phi = (90 + 60 * $k) * [math]::PI / 180
    $xs += ($d + 3) * [math]::Cos($phi) - $s * [math]::Sin($phi)
    $ys += ($d + 3) * [math]::Sin($phi) + $s * [math]::Cos($phi)
}
[FwFea]::RollerX = [double[]]$xs; [FwFea]::RollerY = [double[]]$ys; [FwFea]::Mu = $Mu
# locked-state model geometry for the chosen revision
if ($Rev -eq "A") { [FwFea]::RaceR = 25.0; [FwFea]::RollR = 3.0; [FwFea]::Rland = 24.9; [FwFea]::SWallPos = -4.7;   [FwFea]::HalfWidth = 0.0603 }
else              { [FwFea]::RaceR = 30.0; [FwFea]::RollR = 4.0; [FwFea]::Rland = 29.9; [FwFea]::SWallPos = -5.231; [FwFea]::HalfWidth = 0.0635 }
[FwFea]::Nonlinear = [bool]$Nonlinear; [FwFea]::Steps = $Steps; [FwFea]::Scale = 20.0 / $T; [FwFea]::SpringN = $Spring

switch ($Step) {
    "start"   { $sw = New-Object -ComObject SldWorks.Application; $sw.Visible = $true; "SOLIDWORKS started" }
    "build"   { [FwFea]::BuildSlice($Dir, $T) }
    "open"    { [FwFea]::Open("$Dir\FS_Slice.sldasm") }
    "probe"   { [FwFea]::Probe($Study) }
    "images"  { [FwFea]::SaveImages($Asm, $IsoPng, $FrontPng) }
    "concepts" { [Concepts]::Build($Asm, $Dir) }   # -Asm <Rev B FW_Freewheel_Assembly.sldasm> -Dir <output folder>

    "analyzelocked" { [FwFea]::LockedReport = $true; [FwFea]::RollerX = [double[]]@(); [FwFea]::RollerY = [double[]]@(); [FwFea]::Analyze($Study) }
    "buildlocked" { [FwFea]::BuildLocked($LockDir, $T) }
    "openlocked"  { [FwFea]::Open("$LockDir\FL_Locked.sldasm") }
    "runlocked"   { [FwFea]::CircSign = $CircSign; [FwFea]::LockedReport = $true; [FwFea]::RollerX = [double[]]@(); [FwFea]::RollerY = [double[]]@(); [FwFea]::RunLocked($Study, $Torque, 20.0, $T, $GlobalMm, $StripMm); [FwFea]::Analyze($Study); if ($Csv) { [FwFea]::ExportCsv($Study, $Csv) } }
    "analyze" { [FwFea]::Analyze($Study) }
    "plots"   { New-Item -ItemType Directory -Force "$Dir\plots" | Out-Null; [FwFea]::ExportPlots($Study, "$Dir\plots", $Study) }
    "run"     { [FwFea]::Run($Study, $U, $GlobalMm, $RollerMm, $RaceMm); [FwFea]::Analyze($Study) }
}
