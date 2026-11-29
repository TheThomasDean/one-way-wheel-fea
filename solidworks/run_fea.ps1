# Lock-load FEA of the freewheel through the SOLIDWORKS Simulation API (C# helper in FwFea.cs).
# Usage:
#   powershell -ExecutionPolicy Bypass -File run_fea.ps1 -Step prepare
#   powershell -ExecutionPolicy Bypass -File run_fea.ps1 -Step run -Study Lock_C -U 0.0005
#   powershell -ExecutionPolicy Bypass -File run_fea.ps1 -Step analyze -Study Lock_C
# NOTE: -U is the wheel-OD rotation in RADIANS (SOLIDWORKS treats the circumferential
#       component of a cylindrical-face fixture as an angle). +U is the locking direction.
param(
    [string]$Step = "run",
    [string]$Study = "Lock",
    [double]$U = 0.0005,
    [double]$GlobalMm = 3.0,
    [double]$RollerMm = 0.6,
    [double]$RaceMm = 1.0,
    [double]$Mu = 0.10,          # roller contact friction coefficient
    [string]$Dir = "$env:TEMP\OneWayWheel3"
)
$api = "C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\api\redist"
$refs = "SolidWorks.Interop.sldworks.dll", "SolidWorks.Interop.swconst.dll", "SolidWorks.Interop.cosworks.dll" | ForEach-Object { Join-Path $api $_ }
$refs | ForEach-Object { [Reflection.Assembly]::LoadFrom($_) | Out-Null }
Add-Type -Path (Join-Path $PSScriptRoot "FwFea.cs") -ReferencedAssemblies $refs -WarningAction SilentlyContinue

# roller centres (mm) from the design geometry, for classifying result nodes by part
$d = 18.836; $s = 2.681; $xs = @(); $ys = @()
for ($k = 0; $k -lt 6; $k++) {
    $phi = (90 + 60 * $k) * [math]::PI / 180
    $xs += ($d + 3) * [math]::Cos($phi) - $s * [math]::Sin($phi)
    $ys += ($d + 3) * [math]::Sin($phi) + $s * [math]::Cos($phi)
}
[FwFea]::RollerX = [double[]]$xs; [FwFea]::RollerY = [double[]]$ys; [FwFea]::Mu = $Mu

switch ($Step) {
    "prepare" { [FwFea]::Prepare("$Dir\FW_Freewheel_Assembly.sldasm", "$Dir\FW_Freewheel_FEA.sldasm") }
    "analyze" { [FwFea]::Analyze($Study) }
    "plots"   { New-Item -ItemType Directory -Force "$Dir\plots" | Out-Null; [FwFea]::ExportPlots($Study, "$Dir\plots", $Study) }
    "run"     { [FwFea]::Run($Study, $U, $GlobalMm, $RollerMm, $RaceMm); [FwFea]::Analyze($Study) }
}


