UNITY ?= /Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/MacOS/Unity
BLENDER ?= blender
PY := .venv/bin/python
BLOCK := $(shell for x in -2 -1 0 1 2; do for y in -1 0 1 2 3; do printf '%s_%s,' $$x $$y; done; done | sed 's/,$$//')
SHOTS ?= ref_ne_corner,ref_sw_corner,ref_bay_north,ref_bay_front,ref_king_east,king_bay_west
NIGHT ?= night_front,night_lake,night_skyline,night_harbour,king_bay_west,king_bay_air,ref_bay_north
U := ./pipeline/unity.sh
C := ./pipeline/unity_clone.sh
.PHONY: tv-icons adventures night block compile sounds setup data tiles import bake validate capture test test-py test-edit test-play1 test-play2 test-play3 test-play4 city look build-mac build-ios build-tvos build-visionos
export UNITY BLENDER
setup: ; $(BLENDER) -b --factory-startup --python-exit-code 1 -P pipeline/blender/axis_test.py -- $(CURDIR)/unity/Assets/SixCity/Art/QA/axis_test.fbx && $(U) setup -quit -executeMethod SixCity.Editor.ProjectSetup.Run
# For a city other than Toronto: make import SIXCITY_CITY=sanfrancisco (and the same for data, tiles, city, bake, validate).
export SIXCITY_CITY
CITY_ARG := $(if $(SIXCITY_CITY),-city $(SIXCITY_CITY))
data: ; $(PY) -m pipeline.sixcity.fetch && $(PY) -m pipeline.sixcity.fetch_art && $(PY) -m pipeline.sixcity.osm && $(PY) -m pipeline.sixcity.city && $(PY) -m pipeline.sixcity.signs && $(PY) -m pipeline.sixcity.gamemap
sounds: ; $(PY) -m pipeline.sixcity.sounds make
tiles: ; $(PY) -m pipeline.sixcity.tile boundary && $(PY) -m pipeline.sixcity.lights && $(PY) -m pipeline.sixcity.outer
import: ; $(U) import -quit -executeMethod SixCity.Editor.CityBuilder.All $(CITY_ARG)
city: ; $(U) city -quit -executeMethod SixCity.Editor.CityBuilder.Run $(CITY_ARG)
look: ; $(U) look -quit -executeMethod SixCity.Editor.CityScenes.Look $(CITY_ARG)
# Rebakes the light grid of every tile. import does this too.
bake: ; $(U) bake -quit -executeMethod SixCity.Editor.LightBaker.All $(CITY_ARG)
# Quick look at King and Bay only: rebuilds 25 tiles, their light and the matched cameras.
block: ; $(U) block -quit -executeMethod SixCity.Editor.CityScenes.Block -tiles $(BLOCK) -shots $(SHOTS) $(BLOCK_ARGS) && $(PY) -m pipeline.compare
# Night captures over the tiles as they are.
night: ; $(U) night -quit -executeMethod SixCity.Editor.CityScenes.Relight -night -shots $(NIGHT) -out ../qa/captures/night
# The pictures on the landing screen, taken from the game itself. Run make city afterwards.
adventures:
	$(U) adventures -quit -executeMethod SixCity.Editor.CityScenes.Relight -shots adventure -out ../qa/captures/day
	$(U) adventures -quit -executeMethod SixCity.Editor.CityScenes.Relight -night -shots adventure -out ../qa/captures/night
	$(U) adventures -quit -executeMethod SixCity.Editor.CityScenes.Relight -city sanfrancisco -shots adventure -out ../qa/captures/sf
	$(U) adventures -quit -executeMethod SixCity.Editor.CityScenes.Relight -city sanfrancisco -night -shots adventure -out ../qa/captures/sf-night
	$(PY) -c "from PIL import Image; [Image.open(f'qa/captures/{k}/adventure.png').convert('RGB').save(f'unity/Assets/SixCity/UI/Adventures/{n}.jpg', quality=92) for k, n in (('day', 'day'), ('night', 'night'), ('sf', 'sanfrancisco-day'), ('sf-night', 'sanfrancisco-night'))]"
# The Apple TV icon and top shelf. Run make setup afterwards.
tv-icons:
	$(U) night -quit -executeMethod SixCity.Editor.CityScenes.Relight -night -shots shelf -out ../qa/captures/night
	$(PY) -m pipeline.tv_icons
validate: ; $(PY) -m pipeline.sixcity.validate
capture: ; $(C) capture -quit -executeMethod SixCity.Editor.Capture.Run $(CITY_ARG)
# Suites run side by side on separate clones; results.py fails if any test failed or none ran.
# The main project compiles first: a clone that has to recompile can load assets before their scripts exist.
test: compile ; $(MAKE) -j6 test-py test-edit test-play1 test-play2 test-play3 test-play4; python3 pipeline/results.py
test-py: ; $(PY) -m pytest -q pipeline/tests
test-edit: ; -$(C) test-edit -nographics -runTests -testPlatform EditMode -testResults $(CURDIR)/qa/reports/editmode.xml
test-play1: ; -$(C) test-play1 -runTests -testPlatform PlayMode -testFilter "Drive_|Street|Remote_" -testResults $(CURDIR)/qa/reports/play1mode.xml
test-play2: ; -$(C) test-play2 -runTests -testPlatform PlayMode -testFilter "Game_|Flight|Touch" -testResults $(CURDIR)/qa/reports/play2mode.xml
test-play3: ; -$(C) test-play3 -runTests -testPlatform PlayMode -testFilter "Landing|Television" -testResults $(CURDIR)/qa/reports/play3mode.xml
test-play4: ; -$(C) test-play4 -runTests -testPlatform PlayMode -testFilter "Wharf|Pack_" -testResults $(CURDIR)/qa/reports/play4mode.xml
compile: ; $(U) compile -quit
build-mac: ; $(C) build-mac -executeMethod SixCity.Editor.Builds.Mac
build-ios: ; $(C) build-ios -buildTarget iOS -executeMethod SixCity.Editor.Builds.Ios
build-tvos: ; $(C) build-tvos -buildTarget tvOS -executeMethod SixCity.Editor.Builds.Tvos
build-tvos-sim: ; $(C) build-tvos-sim -buildTarget tvOS -executeMethod SixCity.Editor.Builds.TvosSimulator
build-visionos: ; $(C) build-visionos -buildTarget VisionOS -executeMethod SixCity.Editor.Builds.Visionos
