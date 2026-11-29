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
    [string]$Dir = "$env:TEMP\OneWaySlice"
)
$api = "C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\api\redist"
$refs = "SolidWorks.Interop.sldworks.dll", "SolidWorks.Interop.swconst.dll", "SolidWorks.Interop.cosworks.dll" | ForEach-Object { Join-Path $api $_ }
$refs | ForEach-Object { [Reflection.Assembly]::LoadFrom($_) | Out-Null }
Add-Type -Path (Join-Path $PSScriptRoot "FwFea.cs") -ReferencedAssemblies $refs -WarningAction SilentlyContinue

# roller centres (mm) for classifying result nodes by part
$d = 18.836; $s = 2.681; $xs = @(); $ys = @()
for ($k = 0; $k -lt 6; $k++) {
    $phi = (90 + 60 * $k) * [math]::PI / 180
    $xs += ($d + 3) * [math]::Cos($phi) - $s * [math]::Sin($phi)
    $ys += ($d + 3) * [math]::Sin($phi) + $s * [math]::Cos($phi)
}
[FwFea]::RollerX = [double[]]$xs; [FwFea]::RollerY = [double[]]$ys; [FwFea]::Mu = $Mu
[FwFea]::Nonlinear = [bool]$Nonlinear; [FwFea]::Steps = $Steps; [FwFea]::Scale = 20.0 / $T; [FwFea]::SpringN = $Spring

switch ($Step) {
    "start"   { $sw = New-Object -ComObject SldWorks.Application; $sw.Visible = $true; "SOLIDWORKS started" }
    "build"   { [FwFea]::BuildSlice($Dir, $T) }
    "open"    { [FwFea]::Open("$Dir\FS_Slice.sldasm") }
    "analyze" { [FwFea]::Analyze($Study) }
    "plots"   { New-Item -ItemType Directory -Force "$Dir\plots" | Out-Null; [FwFea]::ExportPlots($Study, "$Dir\plots", $Study) }
    "run"     { [FwFea]::Run($Study, $U, $GlobalMm, $RollerMm, $RaceMm); [FwFea]::Analyze($Study) }
}
