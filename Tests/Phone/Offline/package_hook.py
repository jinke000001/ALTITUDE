import hashlib
import os
import plistlib
import re
import subprocess
import shutil
from pathlib import Path

ROOT=Path(__file__).resolve().parents[3]
MANAGED="Contents/Resources/Data/Managed/Assembly-CSharp.dll"
NATIVE="Contents/PlugIns/AltitudePhone.bundle/Contents/MacOS/AltitudePhone"
APPFILES=("Contents/Info.plist","Contents/MacOS/ALTITUDE",MANAGED,NATIVE)


def require(ok,text):
    if not ok:
        raise ValueError(text)


def version_key(revision):
    if revision:
        require(re.fullmatch(r"[a-f0-9]{7,40}",revision),"use a fixed commit, 7–40 lowercase hex characters")
    return revision


def source(name,revision):
    if version_key(revision):
        return subprocess.check_output(["git","show",revision+":"+name],cwd=ROOT)
    return (ROOT/name).read_bytes()


def verify(app,revision=None):
    """Accept only project builds pinned by the matching app.sha256 manifest."""
    app=app.resolve(strict=True)
    version=app.parent.name
    require(app.parent.parent==ROOT/"Builds" and app.name=="ALTITUDE.app" and
            re.fullmatch(r"[0-9]+(?:\.[0-9]+){2}",version),"choose Builds/x.y.z/ALTITUDE.app")
    prefix=str(app.relative_to(ROOT))+"/"
    # Evidence is intentionally gitignored. The build job writes an absolute
    # file manifest locally. Check local suffixes to allow moving the project.
    manifest=(ROOT/"Evidence"/version/"app.sha256").read_bytes()
    if revision:
        setting=source("ProjectSettings/ProjectSettings.asset",revision).decode("utf-8")
        require(re.search(r"(?m)^  bundleVersion: "+re.escape(version)+"$",setting),
                "source revision and selected app have different versions")
    files={}
    for row in manifest.decode("utf-8").splitlines():
        digest,separator,name=row.partition("  ")
        require(separator and re.fullmatch(r"[0-9a-f]{64}",digest),"invalid manifest")
        if name.startswith(prefix):
            key=name[len(prefix):]
        elif "/"+prefix in name:
            key=name.split("/"+prefix,1)[1]
        else:
            raise ValueError("manifest path does not match selected build")
        require(key not in files,"duplicate manifest path")
        files[key]=digest
    for name in APPFILES:
        path=app/name
        require(path.resolve(strict=True)==path and path.is_file(),"unexpected redirect")
        require(hashlib.sha256(path.read_bytes()).hexdigest()==files.get(name),"manifest mismatch "+name)
    info=plistlib.loads((app/APPFILES[0]).read_bytes())
    require(info.get("CFBundleIdentifier")=="local.zheyun.altitude" and
            info.get("CFBundleExecutable")=="ALTITUDE" and info.get("CFBundleShortVersionString")==version and
            info.get("NSLocalNetworkUsageDescription"),"wrong app identity or missing LAN reason")
    subprocess.run(["codesign","--verify","--strict",app/"Contents/PlugIns/AltitudePhone.bundle"],check=True)
    print("PASS",app.relative_to(ROOT),"manifest",hashlib.sha256(manifest).hexdigest(),flush=True)
    print("App executable + plist + Assembly-CSharp + phone plug-in verified. Mac app not launched.")
    print("Managed",files[MANAGED],"native",files[NATIVE],flush=True)
    return files


def dotnet(work):
    env=os.environ.copy()
    env.update(DOTNET_CLI_HOME=str(work/"dotnet-home"),DOTNET_CLI_TELEMETRY_OPTOUT="1",
               DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1",DOTNET_GENERATE_ASPNET_CERTIFICATE="false",
               DOTNET_NOLOGO="1",DOTNET_PROCESSOR_COUNT="2",NUGET_PACKAGES=str(work/"nuget"))
    sdk=shutil.which("dotnet")
    if not sdk:
        env["DOTNET_ROOT"]="/Users/Shared/Epic Games/UE_5.9/Engine/Binaries/ThirdParty/DotNet/10.0/mac-arm64"
        sdk=env["DOTNET_ROOT"]+"/dotnet"
    return sdk,env


def attach(folder, app, fixture, hashes):
    src=app/MANAGED
    target=folder/"Assembly-CSharp.dll"
    shutil.copyfile(src,target)
    require(hashlib.sha256(target.read_bytes()).hexdigest()==hashes[MANAGED],"app changed during staging")
    texture=folder/"surface"
    texture.mkdir()
    shutil.copyfile(fixture/"Texture.cs.in",texture/"Texture.cs")
    (texture/"Surface.csproj").write_text('''<Project Sdk="Microsoft.NET.Sdk">
    <PropertyGroup>
        <TargetFramework>net10.0</TargetFramework>
        <AssemblyName>UnityEngine.CoreModule</AssemblyName>
        <Version>0.0.0.0</Version>
        <RestoreSources>$(MSBuildThisFileDirectory)</RestoreSources>
    </PropertyGroup></Project>''')
    (folder/"AppPhone.cs").write_text("extern alias selected; global using PhoneLink = selected::Altitude.PhoneLink;\n")
    config=next(folder.glob('*.csproj'))
    config.write_text(config.read_text().replace('</Project>','''<ItemGroup>
        <Compile Remove="surface/**/*.cs" />
        <ProjectReference Include="surface/Surface.csproj" />
        <Reference Include="Assembly-CSharp"><HintPath>Assembly-CSharp.dll</HintPath><Aliases>selected</Aliases></Reference>
    </ItemGroup></Project>'''))
