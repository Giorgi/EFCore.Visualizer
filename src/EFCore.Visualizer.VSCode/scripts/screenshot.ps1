# Saves a PNG screenshot of the whole screen to the path given as the first argument.
# Used by src/test/suite/databases.test.ts on Windows. Run it with -File: without a param() block on purpose, so it
# also runs on machines where PowerShell's prompt is in ConstrainedLanguage mode.
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$bounds = [System.Windows.Forms.SystemInformation]::VirtualScreen
$bitmap = New-Object System.Drawing.Bitmap $bounds.Width, $bounds.Height
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
try {
    $graphics.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
    $bitmap.Save($args[0], [System.Drawing.Imaging.ImageFormat]::Png)
}
finally {
    $graphics.Dispose()
    $bitmap.Dispose()
}
