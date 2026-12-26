#!/bin/zsh
# Device-targeted, unsigned build only. No Apple ID, signing, device or simulator required.
set -euo pipefail
cd "${0:A:h}/../.."
root="$PWD/.work/Phone/iOS"
configuration="${1:-Release}"
case "$configuration" in
  Debug|Release) ;;
  *) echo 'usage: Tools/Phone/build-ios.sh [Release|Debug]'; exit 2 ;;
esac
xcodebuild -project Tools/Phone/iOS/AltitudePad.xcodeproj -scheme AltitudePad \
  -configuration "$configuration" -destination 'generic/platform=iOS' -derivedDataPath "$root" \
  -skipPackageUpdates -disableAutomaticPackageResolution \
  CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO CODE_SIGN_IDENTITY='' build
app="$root/Build/Products/$configuration-iphoneos/AltitudePad.app"
file "$app/AltitudePad"
plutil -lint "$app/Info.plist"
for key in NSCameraUsageDescription NSLocalNetworkUsageDescription NSMotionUsageDescription; do
  plutil -extract "$key" raw -o - "$app/Info.plist"
done
test ! -e "$app/embedded.mobileprovision"
echo 'PASS metadata present, no provisioning profile. Not installed on an iPhone.'
