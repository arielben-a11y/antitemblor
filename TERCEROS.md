# Software de terceros

`Antitemblor.exe` trae adentro .NET 10 y WPF, de Microsoft, para que no haga falta instalar nada.

- La mayor parte de .NET y WPF: [licencia MIT](https://github.com/dotnet/core/blob/main/LICENSE.TXT), © .NET Foundation and Contributors.
- Algunos archivos de Windows (`coreclr.dll`, `wpfgfx_cor3.dll`, `PresentationNative_cor3.dll`, `vcruntime140_cor3.dll`): [.NET Library License](https://dotnet.microsoft.com/dotnet_library_license.htm).
- `D3DCompiler_47_cor3.dll`: [Windows SDK License](https://learn.microsoft.com/legal/windows-sdk/license).

La lista oficial está en [license-information-windows.md](https://github.com/dotnet/core/blob/main/license-information-windows.md).

El filtro parte del método One Euro de Géry Casiez, Nicolas Roussel y Daniel Vogel ([CHI 2012](https://gery.casiez.net/1euro/)). El código es propio.

Los tests usan [xUnit](https://github.com/xunit/xunit) (Apache 2.0), que no va en el programa.
