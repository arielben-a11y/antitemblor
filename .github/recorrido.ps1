# Hace lo que haría una persona: abre, toca Empezar, cierra, vuelve a abrir y desinstala. Revisa cómo queda Windows.
param([string]$Exe)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing
$datos = "$env:LOCALAPPDATA\Antitemblor"; $programa = "$env:LOCALAPPDATA\Programs\Antitemblor"
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'; $fallas = 0

function Ver($que, $bien) { if ($bien) { "BIEN   $que" } else { "FALLA  $que"; $script:fallas++ } }
function Mouse { (Get-ItemProperty 'HKCU:\Control Panel\Mouse' | ForEach-Object { "$($_.MouseSpeed),$($_.MouseThreshold1),$($_.MouseThreshold2)" }) + '/' + [System.Windows.Forms.SystemInformation]::DragSize.Width }
function Arranca { [bool](Get-ItemProperty $run -ErrorAction SilentlyContinue).Antitemblor }
function Corriendo { [bool](Get-Process Antitemblor -ErrorAction SilentlyContinue) }
function Foto($nombre) {
  $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
  $i = New-Object System.Drawing.Bitmap $b.Width, $b.Height
  [System.Drawing.Graphics]::FromImage($i).CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
  $i.Save("$PWD/$nombre.png")
}
function Tocar($propiedad, $valor) {
  $A = [System.Windows.Automation.AutomationElement]
  for ($i = 0; $i -lt 40; $i++) {
    foreach ($p in Get-Process Antitemblor -ErrorAction SilentlyContinue) {
      $c = New-Object System.Windows.Automation.AndCondition @(
        (New-Object System.Windows.Automation.PropertyCondition $A::ProcessIdProperty, $p.Id),
        (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, ([System.Windows.Automation.ControlType]::Button)),
        (New-Object System.Windows.Automation.PropertyCondition $A::$propiedad, $valor))
      foreach ($v in $A::RootElement.FindAll('Children', (New-Object System.Windows.Automation.PropertyCondition $A::ProcessIdProperty, $p.Id))) {
        $b = $v.FindFirst('Descendants', $c)
        if ($b) { $b.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep 1; return }
      }
    }
    Start-Sleep -Milliseconds 500
  }
  throw "No encontré el botón: $valor"
}
Add-Type -Namespace W -Name U -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern System.IntPtr FindWindow(string clase, string titulo);
[DllImport("user32.dll")] public static extern bool PostMessage(System.IntPtr h, uint m, System.IntPtr w, System.IntPtr l);
'@
function ResponderSi($titulo) { # 6 = "Sí" en un cuadro de Windows, en cualquier idioma
  for ($i = 0; $i -lt 20; $i++) {
    $h = [W.U]::FindWindow('#32770', $titulo)
    if ($h -ne [IntPtr]::Zero) { [void][W.U]::PostMessage($h, 0x111, [IntPtr]6, [IntPtr]::Zero); return }
    Start-Sleep -Milliseconds 500
  }
  Foto 'sin-cuadro'; throw "No apareció el cuadro: $titulo"
}

Get-Process Antitemblor -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 1
Remove-Item $datos, $programa -Recurse -Force -ErrorAction SilentlyContinue
try { Set-DisplayResolution -Width 1920 -Height 1080 -Force } catch { "sin cambio de resolución: $_" }

$antes = Mouse
Start-Process $Exe; Start-Sleep 10; Foto bienvenida
Ver 'antes de Empezar no cambia el mouse de Windows' ((Mouse) -eq $antes)
Ver 'antes de Empezar no se configura para arrancar con Windows' (-not (Arranca))
Tocar NameProperty 'Empezar'; Start-Sleep 3; Foto principal
Ver 'Empezar lo deja instalado y arrancando con Windows' ((Test-Path "$programa\Antitemblor.exe") -and (Arranca))
Ver 'Empezar ajusta el mouse de Windows' ((Mouse) -ne $antes)
Tocar NameProperty 'Más opciones'; Foto opciones
Tocar NameProperty 'Cerrar el programa'; ResponderSi 'Cerrar'; Start-Sleep 3
Ver 'Cerrar el programa lo cierra' (-not (Corriendo))
Start-Process "$programa\Antitemblor.exe"; Start-Sleep 4
Tocar NameProperty 'Más opciones'; Tocar NameProperty 'Desinstalar'; ResponderSi 'Desinstalar'; Start-Sleep 12
Ver 'Desinstalar borra el programa' (-not (Corriendo) -and -not (Test-Path $programa))
Ver 'Desinstalar borra los datos' (-not (Test-Path $datos))
Ver 'Desinstalar saca el arranque y los accesos directos' (-not (Arranca) -and -not (Test-Path "$([Environment]::GetFolderPath('Desktop'))\Antitemblor.lnk"))
Ver "Desinstalar deja el mouse como estaba ($antes)" ((Mouse) -eq $antes)
if ($fallas) { throw "Fallaron $fallas" }
