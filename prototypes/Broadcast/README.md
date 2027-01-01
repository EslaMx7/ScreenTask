# Broadcast 01

This standalone Windows Forms study uses generated slides and sample viewers.
It does not capture media, listen on a port, or write ScreenTask settings.
The QR code and Copy link use a reserved example address.
The title bar identifies the simulation. The controls use English for this review.

Run these commands from this directory with .NET 10 on Windows.

```powershell
dotnet run -c Release
dotnet run -c Release -- --verify "$env:TEMP\BroadcastReview"
```

Select Change to switch slides. Use the moon button to switch themes.
Select the viewer count to disconnect a simulated viewer.
Stop and restart sharing to restore the sample viewers.

## Verification

The production solution excludes this project. Run the separate check above after each layout change.
It checks control bounds and button interactions. It saves light and dark window images.
Test the minimum client size at the same DPI as the main preview.
A passing solution build alone cannot detect clipped prototype controls.
