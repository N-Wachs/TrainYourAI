"""Writes the import settings of the textures (compressed, mipmaps): python make_imports.py <texture folder> [--all]"""
import os,glob
import sys
D = sys.argv[1].rstrip('/') + '/'
for f in glob.glob(D+'*.png'):
    n=os.path.basename(f)
    if os.path.exists(f+'.import') and '--all' not in sys.argv:     # keep the ids that Godot has given
        continue
    normal='_normal' in n; orm='_orm' in n
    hq = n.startswith('decals') or 'pcb' in n and 'albedo' in n
    open(f+'.import','w',newline='\n').write(f'''[remap]

importer="texture"
type="CompressedTexture2D"

[deps]

source_file="res://textures/parts/{n}"

[params]

compress/mode=2
compress/high_quality={'true' if hq else 'false'}
compress/lossy_quality=0.7
compress/hdr_compression=1
compress/normal_map={1 if normal else 2}
compress/channel_pack=0
mipmaps/generate=true
mipmaps/limit=-1
roughness/mode=0
process/fix_alpha_border=true
process/premult_alpha=false
process/normal_map_invert_y=false
detect_3d/compress_to=0
''')
