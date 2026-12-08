using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace BrewLib.Util
{
    /// <summary>
    /// Resolves the native libraries of OpenTK and BASS outside of Windows.
    /// OpenTK 3 imports libraries by their Windows or unversioned names, which Mono mapped through OpenTK.dll.config;
    /// modern .NET ignores that file, and unversioned names (libX11.so) only exist when development packages are installed.
    /// BASS is loaded from runtimes/{rid}/native, where it is shipped for each architecture.
    /// </summary>
    public static class NativeLibraries
    {
        private static readonly Dictionary<string, string[]> linuxNames = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["opengl32.dll"] = new[] { "libGL.so.1" },
            ["libGL.so.1"] = new[] { "libGL.so.1", "libGL.so" },
            ["glu32.dll"] = new[] { "libGLU.so.1" },
            ["openal32.dll"] = new[] { "libopenal.so.1" },
            ["SDL2.dll"] = new[] { "libSDL2-2.0.so.0", "libSDL2.so" },
            ["libEGL.dll"] = new[] { "libEGL.so.1" },
            ["libGLES.dll"] = new[] { "libGLESv1_CM.so.1" },
            ["libGLESv2.dll"] = new[] { "libGLESv2.so.2" },
            ["libX11"] = new[] { "libX11.so.6" },
            ["libXi"] = new[] { "libXi.so.6" },
            ["libXcursor.so.1"] = new[] { "libXcursor.so.1" },
            ["libXrandr.so.2"] = new[] { "libXrandr.so.2" },
            ["libXinerama"] = new[] { "libXinerama.so.1" },
            ["libXxf86vm"] = new[] { "libXxf86vm.so.1" },
            ["libdrm"] = new[] { "libdrm.so.2" },
            ["libudev"] = new[] { "libudev.so.1" },
            ["libinput"] = new[] { "libinput.so.10" },
            ["libc"] = new[] { "libc.so.6" },
        };

        private static readonly Dictionary<string, string[]> macNames = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["opengl32.dll"] = new[] { "/System/Library/Frameworks/OpenGL.framework/OpenGL" },
            ["openal32.dll"] = new[] { "/System/Library/Frameworks/OpenAL.framework/OpenAL" },
            ["SDL2.dll"] = new[] { "libSDL2.dylib", "libSDL2-2.0.0.dylib" },
        };

        private static bool registered;

        /// <summary>
        /// Must be called before OpenTK or BASS are used.
        /// </summary>
        public static void Register()
        {
            if (registered || OperatingSystem.IsWindows())
                return;
            registered = true;

            NativeLibrary.SetDllImportResolver(typeof(OpenTK.Toolkit).Assembly, resolveOpenTK);
            NativeLibrary.SetDllImportResolver(typeof(ManagedBass.Bass).Assembly, resolveBundled);
            NativeLibrary.SetDllImportResolver(typeof(ManagedBass.Fx.BassFx).Assembly, resolveBundled);
        }

        private static IntPtr resolveOpenTK(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
        {
            var names = OperatingSystem.IsMacOS() ? macNames : linuxNames;
            if (!names.TryGetValue(libraryName, out var candidates))
                return IntPtr.Zero;

            foreach (var candidate in candidates)
                if (NativeLibrary.TryLoad(candidate, out var handle))
                    return handle;

            Trace.WriteLine($"Native library {libraryName} not found (tried {string.Join(", ", candidates)})");
            return IntPtr.Zero;
        }

        /// <summary>
        /// Loads lib{name}.so from runtimes/{os}-{arch}/native, then falls back to the default search (application folder, system libraries).
        /// </summary>
        private static IntPtr resolveBundled(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
        {
            var fileName = OperatingSystem.IsMacOS() ? $"lib{libraryName}.dylib" : $"lib{libraryName}.so";
            var path = Path.Combine(AppContext.BaseDirectory, "runtimes", RuntimeId, "native", fileName);
            if (File.Exists(path) && NativeLibrary.TryLoad(path, out var handle))
                return handle;

            return IntPtr.Zero;
        }

        /// <summary>
        /// The portable runtime identifier (linux-x64, linux-arm64, osx-arm64...).
        /// RuntimeInformation.RuntimeIdentifier can't be used, it is distribution specific with distribution-built .NET (eg. arch-x64).
        /// </summary>
        public static string RuntimeId
        {
            get
            {
                var os = OperatingSystem.IsWindows() ? "win" : OperatingSystem.IsMacOS() ? "osx" : "linux";
                var architecture = RuntimeInformation.ProcessArchitecture switch
                {
                    Architecture.X64 => "x64",
                    Architecture.X86 => "x86",
                    Architecture.Arm64 => "arm64",
                    Architecture.Arm => "arm",
                    var other => other.ToString().ToLowerInvariant(),
                };
                return $"{os}-{architecture}";
            }
        }
    }
}
