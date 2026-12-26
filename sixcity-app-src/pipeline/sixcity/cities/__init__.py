"""What differs from city to city: data sources, names, streets and landmarks. SIXCITY_CITY picks one."""
import importlib
from ..config import CITY

current = importlib.import_module(f".{CITY}", __name__)
