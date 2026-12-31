# Antitemblor

Programa gratuito para Windows que ayuda a usar el mouse cuando tiembla la mano.

**[Bajar la última versión](https://github.com/arielben-a11y/antitemblor/releases/latest)** · **[Ver la demo](https://claude.ai/artifact/BLEzzD3eVXnZyomxhWCcZF)** · Windows 10 y 11 de 64 bits · en español

![La ventana de Antitemblor](docs/ventana.png)

## Qué hace

- **Al apuntar**, la flecha sigue a la mano pero filtra el temblor. Si movés rápido, te sigue.
- **Al hacer clic**, la flecha queda quieta para que el clic caiga donde apuntaste. Si arrastrás de verdad, se suelta.
- **Se ajusta solo.** Cada 25 minutos de uso mide cómo anda tu mano y pone la ayuda un poco más firme o más suelta.
- **Se apaga cuando quieras** con el botón grande o con Ctrl + Alt + A.

Es una herramienta de accesibilidad. No es un producto médico, no trata ni diagnostica nada, y puede no servirle a todo el mundo.

## Instalar

1. Bajá `Antitemblor.exe` de [la última versión](https://github.com/arielben-a11y/antitemblor/releases/latest) y abrilo.
2. Como el programa no tiene firma digital paga, Windows muestra "Windows protegió su PC". Si lo bajaste de esta página, tocá **Más información** y después **Ejecutar de todas formas**.
3. Tocá **Empezar**. No pide permisos de administrador.

Para comprobar que el archivo es el original, en PowerShell: `Get-FileHash Antitemblor.exe`. El resultado tiene que ser igual al de `Antitemblor.exe.sha256`, publicado al lado del programa.

Para sacarlo: **Más opciones**, **Desinstalar**. Borra el programa y sus datos, y deja el mouse de Windows como estaba.

## Tus datos

- **El programa no se conecta a internet.** No hay cuentas, ni estadísticas, ni envío de nada. Nadie recibe tus datos, tampoco el autor.
- Para ajustarse, guarda en tu computadora los movimientos del mouse alrededor de cada clic. Nunca lo que escribís, ni la pantalla, ni qué programas usás. Las grabaciones de más de 2 días se borran al abrir el programa.
- Están en `%LocalAppData%\Antitemblor`. Las podés borrar, o dejar de guardar, desde **Más opciones**. Si dejás de guardar, la ayuda sigue pero ya no se ajusta sola.
- Si el programa se cae, Windows puede mandarle a Microsoft su informe de errores, según cómo tengas configurado Windows.

Si abrís un issue, no subas esos archivos: muestran cómo se mueve tu mano.

## Lo que cambia en tu computadora

Al tocar Empezar se copia a `%LocalAppData%\Programs\Antitemblor`, crea accesos directos, se abre al prender la computadora, apaga la "precisión mejorada del puntero" y agranda el margen de arrastre de Windows. Todo se deshace al desinstalar.

## Límites

- No ayuda dentro de ventanas abiertas como administrador: ahí el mouse funciona normal.
- No está pensado para juegos.
- Lo usó a diario muy poca gente. Si la flecha te resulta pesada o algo anda mal, apagá la ayuda y contalo en [Issues](https://github.com/arielben-a11y/antitemblor/issues).

## Para programadores

C# y WPF sobre .NET 10. Se compila en Windows, Mac o Linux:

```bash
dotnet test tests/Antitemblor.Motor.Tests
dotnet publish src/Antitemblor.App -c Release -o publicar
```

- `src/Antitemblor.Motor`: filtro, freno al apuntar, clic firme y ajuste automático. No depende de Windows.
- `src/Antitemblor.App`: ventana, gancho de mouse (`WH_MOUSE_LL`), instalación y grabación. No hay gancho de teclado: el atajo usa `RegisterHotKey`.
- `config/predeterminado.json`: todos los valores ajustables, con límites en `Configuracion.Validar`.
- `Antitemblor.exe --autoprueba`: prueba el programa entero en un Windows real. GitHub la corre en cada cambio, y el `.exe` publicado sale de ahí.

## Licencia

[MIT](LICENSE): usalo, copialo y cambialo gratis, sin garantía. Componentes de terceros en [TERCEROS.md](TERCEROS.md).

---

*In English: free, offline Windows app that steadies the mouse pointer for people with hand tremor. The interface is in Spanish. MIT licensed.*
