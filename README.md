# Uno Calculator (Fork Linux — DEB/RPM y corrección de `.` y `,`)

> **Motivo de este fork**
>
> Este repositorio es un fork de [`unoplatform/calculator`](https://github.com/unoplatform/calculator) creado **exclusivamente para Linux** con dos objetivos concretos:
>
> 1. **Solucionar el error de entrada decimal con punto (`.`) y coma (`,`)** reportado en [`unoplatform/calculator#645`](https://github.com/unoplatform/calculator/issues/645):
>    - `Uno.UI.Runtime.Skia.Gtk` 5.6 no mapea `Gdk.Key.period`, `Gdk.Key.comma` ni `Gdk.Key.decimalpoint` (emite `VirtualKey.None`), y reenvía `Gdk.Key.KP_Separator` como `VirtualKey.Separator`, el cual la aplicación ignoraba.
>    - Ahora se aceptan `.` y `,` desde el teclado principal y del teclado numérico (incluyendo `KP_Decimal`, `KP_Separator`, `OemPeriod` y `OemComma`) tanto en la Calculadora (Estándar/Científica) como en el Conversor de Unidades.
> 2. **Empaquetar y distribuir únicamente en formato `.deb` y `.rpm`** para Linux **exclusivamente mediante GitHub Actions** ([`.github/workflows/build-linux-packages.yml`](.github/workflows/build-linux-packages.yml)), publicando ambos instaladores en [GitHub Releases](https://github.com/cpm2608/calculator/releases), incluyendo corrección de compilación de `CalcManager` con GCC 13+/14 (`-include cstdint`).
> 3. **Actualizaciones integradas desde este repositorio**: la app incluye la opción **Actualizaciones** en el menú lateral (y en **Acerca de**), que consulta el último release de `cpm2608/calculator`, descarga e instala el `.deb` o `.rpm` correspondiente (usando `pkexec`) y muestra el botón **Reiniciar app** al finalizar.

## Instalación (Linux)

Descarga el paquete más reciente desde [GitHub Releases](https://github.com/cpm2608/calculator/releases/latest):

### Debian / Ubuntu / derivados (`.deb`)
```bash
sudo dpkg -i uno-calculator_*.deb
sudo apt-get install -f   # solo si faltan dependencias
```

### Fedora / RHEL / openSUSE / derivados (`.rpm`)
```bash
sudo dnf install ./uno-calculator-*.rpm
```

## Actualización desde la aplicación

1. Abre el menú lateral y selecciona **Actualizaciones** (o **Acerca de**).
2. Pulsa **Buscar actualizaciones**.
3. Si hay una versión nueva en `cpm2608/calculator/releases`, pulsa **Descargar e instalar** (se solicitará contraseña con `pkexec`).
4. Una vez instalada, pulsa **Reiniciar app** para abrir la nueva versión.

## Compilación y empaquetado (solo en GitHub Actions)

Todos los binarios y paquetes `.deb`/`.rpm` se compilan y publican automáticamente en **GitHub Actions** al hacer push a `uno`, crear un tag `v*` o ejecutar manualmente el workflow **Build and Release Linux DEB and RPM**. Para publicar una nueva versión, actualiza el archivo [`VERSION`](VERSION).

---

# Uno Calculator (Upstream README)

The Uno Calculator is a port of the [Windows Calculator](https://github.com/microsoft/calculator) to C# and to the [Uno Platform](https://platform.uno) for iOS, macOS, Android, WebAssembly and Linux.

The app provides standard, scientific, and programmer calculator functionality, as well as a set of converters between various units of measurement and currencies.

The Uno Calculator will regularly follow with the Windows Calculator updates. You can get it from the [App Store](https://apps.apple.com/us/app/uno-calculator/id1464736591), [Play Store](https://play.google.com/store/apps/details?id=uno.platform.calculator), [in your browser](https://calculator.platform.uno), [Snap Store for Linux](https://snapcraft.io/uno-calculator) and of course the original calculator on the [Microsoft Store](https://www.microsoft.com/store/apps/9WZDNCRFHVN5).

[![Build Status](https://uno-platform.visualstudio.com/Uno%20Platform/_apis/build/status/Uno%20Platform/Calculator%20CI?branchName=uno)](https://uno-platform.visualstudio.com/Uno%20Platform/_build?definitionId=55&_a=summary)

 ![Calculator Screenshot](docs/Images/CalculatorScreenshot.png)

## Features
- Standard Calculator functionality which offers basic operations and evaluates commands immediately as they are entered.
- Scientific Calculator functionality which offers expanded operations and evaluates commands using order of operations.
- Programmer Calculator functionality which offers common mathematical operations for developers including conversion between common bases.
- Date Calculation functionality which offers the difference between two dates, as well as the ability to add/subtract years, months and/or days to/from a given input date.
- Calculation history and memory capabilities.
- Conversion between many units of measurement.
- Currency conversion based on data retrieved from [Bing](https://www.bing.com).
- [Infinite precision](https://en.wikipedia.org/wiki/Arbitrary-precision_arithmetic) for basic
  arithmetic operations (addition, subtraction, multiplication, division) so that calculations
  never lose precision.

## Getting started
Prerequisites:
- Your computer must be running Windows 10, version 1803 or newer.
- Install the latest version of [Visual Studio](https://developer.microsoft.com/en-us/windows/downloads).
  - Install the "Universal Windows Platform Development" workload.
  - Install the optional "C++ Universal Windows Platform tools" component.
  - Install the Xamarin Development component
  - Install the optional "Mobile C++ development tools" component.
  - Install the latest Windows 10 SDK.

> When using Visual Studio 2019, the `.vsconfig` feature will automatically prompt to install missing components.

- Get the code:
    ```
    git clone https://github.com/unoplatform/calculator
    ```

- Open [src\Calculator.sln](/src/Calculator.sln) in Visual Studio to build and run the Calculator app.

If building for WebAssembly fails, make sure to follow the notes in the `calculator/src/CalcManager/build.sh` file.

## Contributing
We ❤ contributions. The team encourages community feedback and contributions. Please follow our [contributing guidelines](CONTRIBUTING.md).

If Calculator is not working properly, please [file an issue](https://github.com/nventive/calculator/issues).

## Data / Telemetry
This project collects usage data and sends it to App Center to help improve the quality of the calculator.

## Reporting Security Issues
Security issues and bugs should be reported through the [GitHub security tab](https://github.com/nventive/calculator/security).
