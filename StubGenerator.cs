using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.IO;
using System.Text;
using Microsoft.CSharp;

namespace EXEProtectorPro
{
    public class StubGenerator
    {
        private readonly EncryptionManager encryptionManager;

        public StubGenerator()
        {
            encryptionManager = new EncryptionManager();
        }

        public string GenerateStubCode(byte[] encryptedData, byte[] key, byte[] iv, string originalFileName)
        {
            string encryptedDataHex = encryptionManager.ByteArrayToHexString(encryptedData);
            string keyHex = encryptionManager.ByteArrayToHexString(key);
            string ivHex = encryptionManager.ByteArrayToHexString(iv);

            string stubCode = $@"
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;

namespace ProtectedStub
{{
    class Program
    {{
        private static readonly string EncryptedData = ""{encryptedDataHex}"";
        private static readonly string Key = ""{keyHex}"";
        private static readonly string IV = ""{ivHex}"";
        private static readonly string OriginalFileName = ""{originalFileName}.exe"";

        [STAThread]
        static void Main(string[] args)
        {{
            try
            {{
                // Anti-debugging techniques
                if (IsDebuggerAttached())
                {{
                    Environment.Exit(0);
                    return;
                }}

                // Decrypt and execute the original EXE
                byte[] decryptedData = DecryptData();
                if (decryptedData != null && decryptedData.Length > 0)
                {{
                    ExecuteFromMemory(decryptedData, args);
                }}
                else
                {{
                    Environment.Exit(1);
                }}
            }}
            catch
            {{
                Environment.Exit(1);
            }}
        }}

        private static bool IsDebuggerAttached()
        {{
            try
            {{
                return Debugger.IsAttached || Debugger.IsLogging();
            }}
            catch
            {{
                return false;
            }}
        }}

        private static byte[] DecryptData()
        {{
            try
            {{
                byte[] encryptedBytes = HexStringToByteArray(EncryptedData);
                byte[] keyBytes = HexStringToByteArray(Key);
                byte[] ivBytes = HexStringToByteArray(IV);

                using (Aes aes = Aes.Create())
                {{
                    aes.KeySize = 256;
                    aes.BlockSize = 128;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = keyBytes;
                    aes.IV = ivBytes;

                    using (var decryptor = aes.CreateDecryptor(aes.Key, aes.IV))
                    using (var msDecrypt = new MemoryStream(encryptedBytes))
                    using (var csDecrypt = new CryptoStream(msDecrypt, decryptor, CryptoStreamMode.Read))
                    using (var msResult = new MemoryStream())
                    {{
                        csDecrypt.CopyTo(msResult);
                        return msResult.ToArray();
                    }}
                }}
            }}
            catch
            {{
                return null;
            }}
        }}

        private static void ExecuteFromMemory(byte[] exeData, string[] args)
        {{
            try
            {{
                // Method 1: Save to temp and execute (more compatible)
                string tempPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString() + "".exe"");
                File.WriteAllBytes(tempPath, exeData);

                ProcessStartInfo startInfo = new ProcessStartInfo
                {{
                    FileName = tempPath,
                    Arguments = string.Join("" "", args),
                    UseShellExecute = false,
                    CreateNoWindow = false
                }};

                using (Process process = Process.Start(startInfo))
                {{
                    if (process != null)
                    {{
                        process.WaitForExit();
                    }}
                }}

                // Clean up temp file
                try
                {{
                    if (File.Exists(tempPath))
                    {{
                        Thread.Sleep(100);
                        File.Delete(tempPath);
                    }}
                }}
                catch {{ }}
            }}
            catch
            {{
                try
                {{
                    // Method 2: Try Assembly.Load for .NET executables
                    Assembly assembly = Assembly.Load(exeData);
                    MethodInfo entryPoint = assembly.EntryPoint;
                    if (entryPoint != null)
                    {{
                        object[] parameters = entryPoint.GetParameters().Length == 0 ? null : new object[] {{ args }};
                        entryPoint.Invoke(null, parameters);
                    }}
                }}
                catch
                {{
                    // If both methods fail, exit silently
                    Environment.Exit(1);
                }}
            }}
        }}

        private static byte[] HexStringToByteArray(string hex)
        {{
            try
            {{
                int length = hex.Length;
                byte[] bytes = new byte[length / 2];
                for (int i = 0; i < length; i += 2)
                {{
                    bytes[i / 2] = Convert.ToByte(hex.Substring(i, 2), 16);
                }}
                return bytes;
            }}
            catch
            {{
                return null;
            }}
        }}
    }}
}}";

            return stubCode;
        }

        public bool CompileStub(string stubCode, string outputPath)
        {
            try
            {
                // Use the C# compiler to compile the stub
                CSharpCodeProvider provider = new CSharpCodeProvider();
                CompilerParameters parameters = new CompilerParameters();

                // Add necessary references
                parameters.ReferencedAssemblies.Add("System.dll");
                parameters.ReferencedAssemblies.Add("System.Core.dll");
                parameters.ReferencedAssemblies.Add("System.Windows.Forms.dll");
                parameters.ReferencedAssemblies.Add("System.Security.dll");

                // Set compilation options
                parameters.GenerateExecutable = true;
                parameters.OutputAssembly = outputPath;
                parameters.GenerateInMemory = false;
                parameters.IncludeDebugInformation = false;
                parameters.CompilerOptions = "/target:winexe /optimize+";

                // Add compiler options for better protection
                parameters.CompilerOptions += " /define:RELEASE";

                // Compile the code
                CompilerResults results = provider.CompileSourceToFile(parameters, outputPath, stubCode);

                if (results.Errors.HasErrors)
                {
                    StringBuilder errorMessage = new StringBuilder();
                    errorMessage.AppendLine("Compilation errors:");
                    
                    foreach (CompilerError error in results.Errors)
                    {
                        if (!error.IsWarning)
                        {
                            errorMessage.AppendLine($"Line {error.Line}: {error.ErrorText}");
                        }
                    }
                    
                    throw new Exception(errorMessage.ToString());
                }

                return File.Exists(outputPath);
            }
            catch (Exception ex)
            {
                throw new Exception($"Stub compilation failed: {ex.Message}", ex);
            }
        }

        public bool CompileStubWithCSC(string stubCode, string outputPath)
        {
            try
            {
                // Alternative method using csc.exe directly
                string tempSourceFile = Path.GetTempFileName() + ".cs";
                File.WriteAllText(tempSourceFile, stubCode);

                string cscPath = FindCSCPath();
                if (string.IsNullOrEmpty(cscPath))
                {
                    throw new Exception("C# compiler (csc.exe) not found.");
                }

                ProcessStartInfo startInfo = new ProcessStartInfo
                {
                    FileName = cscPath,
                    Arguments = $"/target:winexe /optimize+ /out:\"{outputPath}\" /reference:System.dll /reference:System.Core.dll /reference:System.Windows.Forms.dll /reference:System.Security.dll \"{tempSourceFile}\"",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using (Process process = Process.Start(startInfo))
                {
                    if (process != null)
                    {
                        string output = process.StandardOutput.ReadToEnd();
                        string error = process.StandardError.ReadToEnd();
                        
                        process.WaitForExit();
                        
                        if (process.ExitCode != 0)
                        {
                            throw new Exception($"Compilation failed: {error}");
                        }
                    }
                }

                // Clean up temp file
                try
                {
                    if (File.Exists(tempSourceFile))
                        File.Delete(tempSourceFile);
                }
                catch { }

                return File.Exists(outputPath);
            }
            catch (Exception ex)
            {
                throw new Exception($"CSC compilation failed: {ex.Message}", ex);
            }
        }

        private string FindCSCPath()
        {
            try
            {
                // Try common locations for csc.exe
                string[] possiblePaths = {
                    @"C:\Program Files (x86)\Microsoft Visual Studio\2019\Professional\MSBuild\Current\Bin\Roslyn\csc.exe",
                    @"C:\Program Files (x86)\Microsoft Visual Studio\2019\Community\MSBuild\Current\Bin\Roslyn\csc.exe",
                    @"C:\Program Files (x86)\Microsoft Visual Studio\2017\Professional\MSBuild\15.0\Bin\Roslyn\csc.exe",
                    @"C:\Program Files (x86)\Microsoft Visual Studio\2017\Community\MSBuild\15.0\Bin\Roslyn\csc.exe",
                    @"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe",
                    @"C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
                };

                foreach (string path in possiblePaths)
                {
                    if (File.Exists(path))
                        return path;
                }

                // Try to find via PATH environment variable
                string pathEnv = Environment.GetEnvironmentVariable("PATH");
                if (!string.IsNullOrEmpty(pathEnv))
                {
                    foreach (string path in pathEnv.Split(';'))
                    {
                        string cscPath = Path.Combine(path.Trim(), "csc.exe");
                        if (File.Exists(cscPath))
                            return cscPath;
                    }
                }

                return string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}