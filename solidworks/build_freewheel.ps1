# One-direction wheel (roller-clutch freewheel) builder for SOLIDWORKS 2026.
# Drives SOLIDWORKS through COM. All dimensions below are in mm (converted to m for the API).
#
# Mechanism: a hub with N flat ramps sits inside the wheel's bore (outer race).
# A dowel-pin roller sits on each ramp and a small spring pushes it toward the narrow
# end of the wedge. Turn the wheel one way and friction drags the rollers into the
# narrow gap, so it locks. Turn it the other way and the rollers move into the wide gap and slip.

param([string]$OutDir = "$env:TEMP\OneWayWheel")   # keep this path short; SOLIDWORKS needs the folder to exist
New-Item -ItemType Directory -Force $OutDir | Out-Null

# ---------------- design parameters (mm, deg) ----------------
# Rev B (durability): Ø60 bore and Ø8 rollers (was Ø50 / Ø6), pocket corner fillets,
# side plates that overlap the wheel face as a dirt shield. Rev A values in brackets.
$R_race    = 30.0     # wheel bore radius (dia 60 H7)                       [25]
$r_roll    = 4.0      # roller radius (dia 8 x 20 dowel pin, ISO 8734)      [3]
$L_roll    = 20.0     # roller length
$alpha     = 7.0      # wedge angle (deg). Must be < 2*atan(mu), about 11 deg for steel on steel
$N         = 6        # number of rollers
$R_land    = 29.9     # hub land radius (lands also act as a plain bushing) [24.9]
$spring_gap = 4.4     # space between the locked roller and the spring wall (spring or 4 mm cord)
$r_fillet  = 0.5      # fillet in the pocket corner (ramp flat to spring wall)  [sharp]
$W_hub     = 20.6     # hub width
$W_wheel   = 20.4     # wheel width (slightly less than hub so side plates clamp the hub, not the wheel)
$R_wheel   = 50.0     # wheel outer radius (dia 100)
$R_plate   = 35.0     # side plate radius: overlaps the wheel face by 5 mm   [30]
$T_plate   = 2.0      # side plate thickness
$bore      = 6.0      # hub bore radius (dia 12 D-shaft)
$dflat     = 5.0      # D-flat distance from center (11 mm across flat)
$pcd_r     = 15.0     # screw circle radius
$tap_r     = 1.65     # M4 tap drill radius (3.3)
$clr_r     = 2.25     # M4 clearance radius (4.5)

# derived ramp geometry
$a = $alpha * [math]::PI / 180
$d = ($R_race - $r_roll) * [math]::Cos($a) - $r_roll      # flat distance from center
$s_roll = ($R_race - $r_roll) * [math]::Sin($a)           # roller center position along ramp at lock
$s_wall = $s_roll - $r_roll - $spring_gap                 # spring wall position along ramp
Write-Host ("Ramp flat distance d = {0:N3} mm, roller lock position s = {1:N3} mm, free gap = {2:N3} mm" -f $d, $s_roll, ($R_race - $r_roll - $d - $r_roll))

function M([double]$mm) { return $mm / 1000.0 }

$BF = [System.Reflection.BindingFlags]
function Unwrap($v) { if ($null -eq $v) { return $null }; return $v.PSObject.BaseObject }
function C($o, [string]$name) {
    $a = New-Object 'object[]' $args.Count
    for ($i = 0; $i -lt $args.Count; $i++) { $a[$i] = Unwrap $args[$i] }
    [System.__ComObject].InvokeMember($name, $BF::InvokeMethod, $null, $o, $a)
}
function P($o, [string]$name) { [System.__ComObject].InvokeMember($name, $BF::GetProperty, $null, $o, $null) }
function SetP($o, [string]$name, $val) { [System.__ComObject].InvokeMember($name, $BF::SetProperty, $null, $o, [object[]]@($val)) | Out-Null }
# ---------------- SOLIDWORKS session ----------------
$sw = New-Object -ComObject SldWorks.Application
SetP $sw "Visible" $true
$tplPart = C $sw "GetUserPreferenceStringValue" 8   # swDefaultTemplatePart
$tplAsm  = C $sw "GetUserPreferenceStringValue" 9   # swDefaultTemplateAssembly
if (-not $tplPart -or -not (Test-Path $tplPart)) {
    $tplPart = (Get-ChildItem "C:\ProgramData\SOLIDWORKS" -Recurse -Filter "*.prtdot" -ErrorAction SilentlyContinue | Select-Object -First 1).FullName
}
if (-not $tplAsm -or -not (Test-Path $tplAsm)) {
    $tplAsm = (Get-ChildItem "C:\ProgramData\SOLIDWORKS" -Recurse -Filter "*.asmdot" -ErrorAction SilentlyContinue | Select-Object -First 1).FullName
}
Write-Host "Part template: $tplPart"
Write-Host "Asm template:  $tplAsm"

function New-Part {
    $m = C $sw "NewDocument" $tplPart 0 0.0 0.0
    if ($null -eq $m) { throw "Could not create part from template $tplPart" }
    return $m
}

function SkM($m) { P $m "SketchManager" }
function FeM($m) { P $m "FeatureManager" }

function Start-FrontSketch($m) {
    C $m "ClearSelection2" $true | Out-Null
    $ok = C (P $m "Extension") "SelectByID2" "Front Plane" "PLANE" 0.0 0.0 0.0 $false 0 ([System.Runtime.InteropServices.DispatchWrapper]::new([object]$null)) 0
    if (-not $ok) { throw "Could not select Front Plane" }
    C (SkM $m) "InsertSketch" $true | Out-Null
    SetP (SkM $m) "AddToDB" $true
}

function Select-LastSketch($m) {
    SetP (SkM $m) "AddToDB" $false
    C (SkM $m) "InsertSketch" $true | Out-Null     # close sketch
    C $m "ClearSelection2" $true | Out-Null
    $f = C $m "FeatureByPositionReverse" 0
    C $f "Select2" $false 0 | Out-Null
}

function Circle($m, [double]$x, [double]$y, [double]$r) {
    $e = C (SkM $m) "CreateCircleByRadius" (M $x) (M $y) 0.0 (M $r)
    if ($null -eq $e) { throw "circle failed at $x,$y r=$r" }
}
function Line($m, [double]$x1, [double]$y1, [double]$x2, [double]$y2) {
    $e = C (SkM $m) "CreateLine" (M $x1) (M $y1) 0.0 (M $x2) (M $y2) 0.0
    if ($null -eq $e) { throw "line failed" }
}
function Arc($m, [double]$x1, [double]$y1, [double]$x2, [double]$y2, [int]$dir) {
    # arc centred on origin, from p1 to p2; dir +1 = CCW
    $e = C (SkM $m) "CreateArc" 0.0 0.0 0.0 (M $x1) (M $y1) 0.0 (M $x2) (M $y2) 0.0 ([int16]$dir)
    if ($null -eq $e) { throw "arc failed" }
}

function ArcC($m, [double]$xc, [double]$yc, [double]$x1, [double]$y1, [double]$x2, [double]$y2, [int]$dir) {
    # arc about (xc, yc) from p1 to p2; dir +1 = CCW
    $e = C (SkM $m) "CreateArc" (M $xc) (M $yc) 0.0 (M $x1) (M $y1) 0.0 (M $x2) (M $y2) 0.0 ([int16]$dir)
    if ($null -eq $e) { throw "arc failed" }
}

function Extrude($m, [double]$depth) {
    $f = C (FeM $m) "FeatureExtrusion2" $true $false $false 0 0 (M $depth) 0.0 `
        $false $false $false $false 0.0 0.0 $false $false $false $false `
        $true $true $true 0 0.0 $false
    if ($null -eq $f) { throw "Extrusion failed" }
    return $f
}
function CutThrough($m) {
    $f = C (FeM $m) "FeatureCut4" $false $false $false 1 1 0.01 0.01 `
        $false $false $false $false 0.0 0.0 $false $false $false $false `
        $false $true $true $false $true $false 0 0.0 $false $false
    if ($null -eq $f) { throw "Cut failed" }
    return $f
}

function Save-Doc($m, [string]$name) {
    $path = Join-Path $OutDir $name
    C $m "ForceRebuild3" $false | Out-Null
    $err = C $m "SaveAs3" $path 0 1
    if ($err -ne 0) { throw "Save failed for $path (code $err)" }
    Write-Host "Saved $path"
    return $path
}

function Set-Material($m, [string]$mat) {
    try { C $m "SetMaterialPropertyName2" "" "solidworks materials.sldmat" $mat | Out-Null } catch { Write-Host "  (material '$mat' not set: $_)" }
}

# ---------------- HUB (inner race with ramps) ----------------
$hub = New-Part
Start-FrontSketch $hub
Circle $hub 0 0 $R_land
Select-LastSketch $hub
Extrude $hub $W_hub | Out-Null

Start-FrontSketch $hub
$Rout = $R_race + 1.0   # pocket outline closes outside the part
for ($k = 0; $k -lt $N; $k++) {
    $phi = (90 + 360.0 * $k / $N) * [math]::PI / 180
    $nx = [math]::Cos($phi); $ny = [math]::Sin($phi)       # ramp normal (outward)
    $tx = -[math]::Sin($phi); $ty = [math]::Cos($phi)      # ramp tangent (CCW = toward narrow end)
    # spring-wall foot on the ramp
    $wx = $d * $nx + $s_wall * $tx; $wy = $d * $ny + $s_wall * $ty
    # spring wall runs along +n out to Rout
    $nw = [math]::Sqrt($Rout * $Rout - $s_wall * $s_wall)
    $wox = $nw * $nx + $s_wall * $tx; $woy = $nw * $ny + $s_wall * $ty
    # ramp runs along +t out to Rout
    $se = [math]::Sqrt($Rout * $Rout - $d * $d)
    $ex = $d * $nx + $se * $tx; $ey = $d * $ny + $se * $ty
    # fillet in the corner between the ramp flat and the spring wall (tangent to both)
    $f = $r_fillet
    $fcx = $wx + $f * ($nx + $tx); $fcy = $wy + $f * ($ny + $ty)
    $ftx = $wx + $f * $tx; $fty = $wy + $f * $ty      # tangent point on the flat
    $fwx = $wx + $f * $nx; $fwy = $wy + $f * $ny      # tangent point on the wall
    Line $hub $ftx $fty $ex $ey        # ramp flat
    Arc  $hub $wox $woy $ex $ey 1      # outer closing arc (CCW from wall to ramp end)
    Line $hub $wox $woy $fwx $fwy      # spring wall
    ArcC $hub $fcx $fcy $ftx $fty $fwx $fwy 1   # corner fillet
}
# D-bore
$x0 = [math]::Sqrt($bore * $bore - $dflat * $dflat)
Arc  $hub $x0 (-$dflat) (-$x0) (-$dflat) 1
Line $hub (-$x0) (-$dflat) $x0 (-$dflat)
# M4 tapped holes (tap drill) for side plates
foreach ($ang in 30, 150, 270) {
    $t = $ang * [math]::PI / 180
    Circle $hub ($pcd_r * [math]::Cos($t)) ($pcd_r * [math]::Sin($t)) $tap_r
}
Select-LastSketch $hub
CutThrough $hub | Out-Null
Set-Material $hub "AISI 4340 Steel, normalized"
$hubPath = Save-Doc $hub "FW_Hub.sldprt"

# ---------------- WHEEL (outer race) ----------------
$wheel = New-Part
Start-FrontSketch $wheel
Circle $wheel 0 0 $R_wheel
Circle $wheel 0 0 $R_race
Select-LastSketch $wheel
Extrude $wheel $W_wheel | Out-Null
Set-Material $wheel "AISI 4340 Steel, normalized"
$wheelPath = Save-Doc $wheel "FW_Wheel.sldprt"

# ---------------- ROLLER (dowel pin) ----------------
$roll = New-Part
Start-FrontSketch $roll
Circle $roll 0 0 $r_roll
Select-LastSketch $roll
Extrude $roll $L_roll | Out-Null
Set-Material $roll "AISI 52100"
$rollPath = Save-Doc $roll ("FW_Roller_{0}x{1}.sldprt" -f (2 * $r_roll), $L_roll)

# ---------------- SIDE PLATE ----------------
$plate = New-Part
Start-FrontSketch $plate
Circle $plate 0 0 $R_plate
Circle $plate 0 0 ($bore + 0.25)
foreach ($ang in 30, 150, 270) {
    $t = $ang * [math]::PI / 180
    Circle $plate ($pcd_r * [math]::Cos($t)) ($pcd_r * [math]::Sin($t)) $clr_r
}
Select-LastSketch $plate
Extrude $plate $T_plate | Out-Null
Set-Material $plate "AISI 1020"
$platePath = Save-Doc $plate "FW_SidePlate.sldprt"

# ---------------- ASSEMBLY ----------------
$asm = C $sw "NewDocument" $tplAsm 0 0.0 0.0
if ($null -eq $asm) { throw "Could not create assembly" }
function Add-Comp([string]$path, [double]$x, [double]$y, [double]$z) {
    $c = C $asm "AddComponent5" $path 0 "" $false "" (M $x) (M $y) (M $z)
    if ($null -eq $c) { throw "AddComponent failed for $path" }
    return $c
}
# AddComponent places the component's bounding-box centre at the point given,
# so z values below are the centres of each part's thickness.
Add-Comp $hubPath   0 0 ($W_hub / 2)                 | Out-Null
Add-Comp $wheelPath 0 0 ($W_hub / 2)                 | Out-Null
for ($k = 0; $k -lt $N; $k++) {
    $phi = (90 + 360.0 * $k / $N) * [math]::PI / 180
    $cx = ($d + $r_roll) * [math]::Cos($phi) - $s_roll * [math]::Sin($phi)
    $cy = ($d + $r_roll) * [math]::Sin($phi) + $s_roll * [math]::Cos($phi)
    Add-Comp $rollPath $cx $cy ($W_hub / 2)          | Out-Null
}
Add-Comp $platePath 0 0 (-$T_plate / 2)             | Out-Null
Add-Comp $platePath 0 0 ($W_hub + $T_plate / 2)     | Out-Null
C $asm "ForceRebuild3" $false | Out-Null
C $asm "ViewZoomtofit2" | Out-Null
$asmPath = Join-Path $OutDir "FW_Freewheel_Assembly.sldasm"
$err = C $asm "SaveAs3" $asmPath 0 1
Write-Host "Assembly save code: $err -> $asmPath"





