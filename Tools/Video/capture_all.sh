#!/bin/zsh
# Quay lại toàn bộ (hoặc một số) video mốc tái dựng: build bản quay → quay ảnh → trộn tiếng → ghép mp4.
#   Tools/Video/capture_all.sh            # cả 11 video
#   Tools/Video/capture_all.sh V01,d39    # chỉ vài mã
# Cần: Unity 6000.6.7f1, python có numpy + soundfile (đặt PY=... nếu khác).
set -e
cd "$(dirname "$0")/../.."
UNITY="/Applications/Unity/Hub/Editor/6000.6.7f1/Unity.app/Contents/MacOS/Unity"
PY="${PY:-$TMPDIR/pilenv/bin/python}"
CODES="$1"
rm -f Temp/UnityLockfile
"$UNITY" -batchmode -quit -projectPath . -executeMethod RETURN72.EditorTools.Return72VideoEncode.BuildCapturePlayer -logFile Logs/video_build_capture.log
mkdir -p Logs/video_frames
"Builds/capture/RETURN72_Capture.app/Contents/MacOS/"* -batchmode -screen-width 1280 -screen-height 720 \
  -r72capture "$PWD/Logs/video_frames" ${CODES:+-r72codes $CODES} -logFile Logs/video_player.log
"$PY" -I Tools/Video/make_capture_audio.py
rm -f Temp/UnityLockfile
"$UNITY" -batchmode -projectPath . -executeMethod RETURN72.EditorTools.Return72VideoEncode.EncodeAll -logFile Logs/video_encode.log
grep "RETURN72 Video" Logs/video_encode.log
