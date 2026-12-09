"""
Bridges for lazurite (veka0's material tool): runtime patches that teach it a material format, or a layout of one,
before a lazurite release reads it. Everything that reads a material imports this first, and builds run it as a
drop-in for the lazurite CLI (`python scripts/lazurite_patched.py build ...`). The Vanilla RTX App runs an identical
copy (its repository's src/Modules/ShaderMods/Lazurite/; scripts/audit.py says when they differ).

None is needed now: lazurite 0.13.0 reads and writes back formats 22 to 28 in all their layouts, every game's materials
and every .rtpack published, byte for byte.

A bridge is written against one lazurite's internals, so it applies only up to the version it was written for:

    if LAZURITE <= (0, 13, 0):
        ...  # patch lazurite's classes

Every newer lazurite is then tried without it. `build.bat lazurite` keeps a release only if it reads and writes back
every game's materials byte for byte by itself, and the App's gate does the same on each user's machine, so a bridge
falls out of use the day lazurite covers what it bridged, with nothing changed here; delete it then. Worked examples,
for lazurite 0.11-0.12 (format 26's platform strings and buffer layouts, format 28's shader pool): this file's git
history.
"""

import re
from importlib.metadata import version

# The installed lazurite's version, e.g. (0, 13, 0): what a bridge's condition compares.
LAZURITE = tuple(int(n) for n in re.findall(r"\d+", version("lazurite"))[:3])


if __name__ == "__main__":
    from lazurite.cli import main

    main()
