"""An L-shaped solid 4 m east, 2 m north and 3 m up from the origin."""
import pathlib, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from common import export, mesh_object, reset

reset()
v = [(0, 0, 0), (4, 0, 0), (4, 2, 0), (0, 2, 0), (0, 0, 3), (1, 0, 3), (1, 2, 3), (0, 2, 3), (1, 0, 1), (4, 0, 1), (4, 2, 1), (1, 2, 1)]
f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 4, 7, 3), (1, 2, 10, 9), (8, 9, 10, 11), (5, 8, 11, 6), (0, 1, 9, 8, 5, 4), (3, 7, 6, 11, 10, 2)]
mesh_object("axis_test", v, f, ["mat_test"])
export(sys.argv[sys.argv.index("--") + 1])
