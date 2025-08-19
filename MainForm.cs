using System;
using System.IO;
using System.Windows.Forms;
using System.Threading.Tasks;

namespace EXEProtectorPro
{
    public partial class MainForm : Form
    {
        private string selectedFilePath = string.Empty;
        private EncryptionManager encryptionManager;
        private StubGenerator stubGenerator;

        public MainForm()
        {
            InitializeComponent();
            encryptionManager = new EncryptionManager();
            stubGenerator = new StubGenerator();
            
            // Set form icon and styling
            this.Icon = SystemIcons.Shield;
        }

        private void btnSelectEXE_Click(object sender, EventArgs e)
        {
            try
            {
                using (OpenFileDialog openFileDialog = new OpenFileDialog())
                {
                    openFileDialog.Filter = "Executable Files (*.exe)|*.exe|All Files (*.*)|*.*";
                    openFileDialog.Title = "Select EXE File to Protect";
                    openFileDialog.CheckFileExists = true;
                    openFileDialog.CheckPathExists = true;

                    if (openFileDialog.ShowDialog() == DialogResult.OK)
                    {
                        selectedFilePath = openFileDialog.FileName;
                        txtFilePath.Text = selectedFilePath;
                        btnProtectEXE.Enabled = true;
                        
                        UpdateStatus($"Selected: {Path.GetFileName(selectedFilePath)}");
                    }
                }
            }
            catch (Exception ex)
            {
                ShowError($"Error selecting file: {ex.Message}");
            }
        }

        private async void btnProtectEXE_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(selectedFilePath) || !File.Exists(selectedFilePath))
            {
                ShowError("Please select a valid EXE file first.");
                return;
            }

            try
            {
                // Disable buttons during processing
                btnSelectEXE.Enabled = false;
                btnProtectEXE.Enabled = false;
                progressBar.Value = 0;
                
                UpdateStatus("Starting protection process...");
                progressBar.Value = 10;

                // Read the original EXE file
                UpdateStatus("Reading EXE file...");
                byte[] originalData = await Task.Run(() => File.ReadAllBytes(selectedFilePath));
                progressBar.Value = 25;

                // Encrypt the file
                UpdateStatus("Encrypting EXE file...");
                var encryptionResult = await Task.Run(() => encryptionManager.EncryptData(originalData));
                progressBar.Value = 50;

                // Generate stub code
                UpdateStatus("Generating protection stub...");
                string stubCode = stubGenerator.GenerateStubCode(
                    encryptionResult.EncryptedData, 
                    encryptionResult.Key, 
                    encryptionResult.IV,
                    Path.GetFileNameWithoutExtension(selectedFilePath)
                );
                progressBar.Value = 75;

                // Compile and save the protected EXE
                UpdateStatus("Compiling protected executable...");
                string outputPath = Path.Combine(
                    Path.GetDirectoryName(selectedFilePath),
                    Path.GetFileNameWithoutExtension(selectedFilePath) + "_Protected.exe"
                );

                bool success = await Task.Run(() => stubGenerator.CompileStub(stubCode, outputPath));
                progressBar.Value = 100;

                if (success)
                {
                    UpdateStatus($"Protection completed successfully! Output: {Path.GetFileName(outputPath)}");
                    MessageBox.Show(
                        $"EXE file has been successfully protected!\n\nProtected file saved as:\n{outputPath}",
                        "Protection Complete",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information
                    );
                }
                else
                {
                    throw new Exception("Failed to compile the protection stub.");
                }
            }
            catch (Exception ex)
            {
                ShowError($"Protection failed: {ex.Message}");
                progressBar.Value = 0;
            }
            finally
            {
                // Re-enable buttons
                btnSelectEXE.Enabled = true;
                btnProtectEXE.Enabled = !string.IsNullOrEmpty(selectedFilePath);
            }
        }

        private void UpdateStatus(string message)
        {
            if (InvokeRequired)
            {
                Invoke(new Action<string>(UpdateStatus), message);
                return;
            }
            
            lblStatus.Text = message;
            Application.DoEvents();
        }

        private void ShowError(string message)
        {
            if (InvokeRequired)
            {
                Invoke(new Action<string>(ShowError), message);
                return;
            }

            UpdateStatus("Error occurred during protection process");
            MessageBox.Show(message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}