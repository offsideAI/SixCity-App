UNITY ?= /Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/MacOS/Unity
BLENDER ?= blender
PY := .venv/bin/python
U := ./pipeline/unity.sh
C := ./pipeline/unity_clone.sh
.PHONY: setup data tiles import bake validate capture test test-py test-edit test-play1 test-play2 city look build-mac build-ios build-tvos build-visionos
export UNITY BLENDER
setup: ; $(BLENDER) -b --factory-startup --python-exit-code 1 -P pipeline/blender/axis_test.py -- $(CURDIR)/unity/Assets/SixCity/Art/QA/axis_test.fbx && $(U) setup -quit -executeMethod SixCity.Editor.ProjectSetup.Run
data: ; $(PY) -m pipeline.sixcity.fetch && $(PY) -m pipeline.sixcity.fetch_art && $(PY) -m pipeline.sixcity.osm && $(PY) -m pipeline.sixcity.city && $(PY) -m pipeline.sixcity.signs && $(PY) -m pipeline.sixcity.gamemap
tiles: ; $(PY) -m pipeline.sixcity.tile boundary
import: ; $(U) import -quit -executeMethod SixCity.Editor.CityBuilder.All
city: ; $(U) city -quit -executeMethod SixCity.Editor.CityBuilder.Run
look: ; $(U) look -quit -executeMethod SixCity.Editor.CityScenes.Look
bake: ; $(U) bake -quit -executeMethod SixCity.Editor.Bake.Run
validate: ; $(PY) -m pipeline.sixcity.validate
capture: ; $(C) capture -quit -executeMethod SixCity.Editor.Capture.Run
# Suites run side by side on separate clones; results.py fails if any test failed or none ran.
test: ; $(MAKE) -j4 test-py test-edit test-play1 test-play2; python3 pipeline/results.py
test-py: ; $(PY) -m pytest -q pipeline/tests
test-edit: ; -$(C) test-edit -nographics -runTests -testPlatform EditMode -testResults $(CURDIR)/qa/reports/editmode.xml
test-play1: ; -$(C) test-play1 -runTests -testPlatform PlayMode -testFilter "Drive_|Street" -testResults $(CURDIR)/qa/reports/play1mode.xml
test-play2: ; -$(C) test-play2 -runTests -testPlatform PlayMode -testFilter "Game_|Flight" -testResults $(CURDIR)/qa/reports/play2mode.xml
build-mac: ; $(C) build-mac -executeMethod SixCity.Editor.Builds.Mac
build-ios: ; $(C) build-ios -buildTarget iOS -executeMethod SixCity.Editor.Builds.Ios
build-tvos: ; $(C) build-tvos -buildTarget tvOS -executeMethod SixCity.Editor.Builds.Tvos
build-visionos: ; $(C) build-visionos -buildTarget VisionOS -executeMethod SixCity.Editor.Builds.Visionos
