@echo Make sure that the version is correctly specified in Directory.Build.props
@echo This batch compiles, packages and moves to the local packages repository
@pause
md .\nupkgs
dotnet restore
dotnet build -c Release
dotnet pack -c Release --no-build -o .\nupkgs
xcopy .\nupkgs\*.nupkg C:\Data\Unn\OneDrivePersonal\OneDrive\Benghi\FastViewer
del .\nupkgs\*.nupkg 
rmdir .\nupkgs
