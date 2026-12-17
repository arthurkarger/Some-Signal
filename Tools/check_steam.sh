#!/bin/sh
set -eu
cd "$(dirname "$0")/.."
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
mcs -langversion:latest -r:System.Runtime.Serialization -out:"$tmp/steam.exe" Tools/check_steam.cs Tools/ListenerChecks.cs Tools/CryChecks.cs \
    Assets/Scripts/CryCampaign.cs Assets/Scripts/FmBand.cs Assets/Scripts/PictureClue.cs Assets/Scripts/RadioCampaign*.cs \
    Assets/Scripts/ListenerPersistence.cs Assets/Scripts/ListenerNarrative.cs Assets/Scripts/ListenerRadio.cs Assets/Scripts/ListenerPlanner.cs Assets/Scripts/ListenerPsychology.cs Assets/Scripts/ListenerMemory.cs Assets/Scripts/ListenerBehavior.cs Assets/Scripts/ListenerInput.cs Assets/Scripts/ListenerState.cs Assets/Scripts/ListenerSettings.cs Assets/Scripts/BathroomCampaign.cs Assets/Scripts/BathroomTransmissionVariant.cs \
    Assets/Scripts/BathroomHumidityController.cs Assets/Scripts/BathroomFailureController.cs
mono "$tmp/steam.exe"
