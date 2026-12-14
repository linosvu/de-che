"""Deterministic periodic terrain tiles. Run with Blender's bundled Python/numpy.
No source art or .blend is modified. PNG encoder uses only the standard library.
"""
from pathlib import Path
import json, struct, zlib
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'de-che/assets/terrain'
OUT.mkdir(parents=True, exist_ok=True)
N = 512
rng = np.random.default_rng(83017)

def png(path, rgb):
    pixels = np.clip(rgb * 255 + .5, 0, 255).astype(np.uint8)
    h, w, _ = pixels.shape
    def chunk(name, data):
        return struct.pack('>I', len(data)) + name + data + struct.pack('>I', zlib.crc32(name + data) & 0xffffffff)
    raw = b''.join(b'\0' + row.tobytes() for row in pixels)
    path.write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w,h,8,2,0,0,0)) + chunk(b'IDAT',zlib.compress(raw,9)) + chunk(b'IEND',b''))

def periodic_noise(cells):
    # Lattice indices wrap; interpolation and derivatives agree across every edge.
    grid = rng.random((cells,cells))
    axis = np.arange(N) * cells / N
    indices = np.floor(axis).astype(int)
    t = axis - indices
    t = t*t*t*(t*(t*6-15)+10)
    a, b = indices % cells, (indices+1) % cells
    lo = grid[a[:,None],a[None,:]]*(1-t[None,:])+grid[a[:,None],b[None,:]]*t[None,:]
    hi = grid[b[:,None],a[None,:]]*(1-t[None,:])+grid[b[:,None],b[None,:]]*t[None,:]
    return lo*(1-t[:,None])+hi*t[:,None]

metrics = {}
macro_noise=periodic_noise(7)*.65+periodic_noise(17)*.35
png(OUT/'blend_noise.png',np.repeat(macro_noise[:,:,None],3,axis=2))
for kind, dark, light in [
    ('grass',(.255,.335,.135),(.49,.55,.265)),
    ('dirt',(.315,.225,.135),(.52,.405,.265)),
    ('sand',(.58,.49,.315),(.79,.71,.49)),
]:
    broad = periodic_noise(8)*.42 + periodic_noise(19)*.32 + periodic_noise(53)*.26
    fine = periodic_noise(155)
    height = broad*.65 + fine*.35
    weight = np.clip(broad*.85 + fine*.15,0,1)
    color = np.array(dark)[None,None,:]*(1-weight[:,:,None])+np.array(light)[None,None,:]*weight[:,:,None]
    if kind == 'grass':
        # Short scattered blades, with wraparound copies for blades crossing an edge.
        yy, xx = np.mgrid[0:N,0:N]
        blades = np.zeros((N,N))
        for _ in range(4200):
            x,y = rng.uniform(0,N,2)
            length = rng.uniform(1.2,3.6)
            dx = (xx-x+N/2)%N-N/2
            dy = (yy-y+N/2)%N-N/2
            mark = np.exp(-((dx+dy*.35)/.65)**2-(dy/length)**2)
            blades += mark * rng.choice([-.07,.065])
        color += blades[:,:,None]*np.array([.8,1.,.45])
        height += blades*.6
    else:
        color += (fine[:,:,None]-.5)*(.075 if kind=='dirt' else .035)
    png(OUT/f'{kind}_albedo.png',color)
    dx=(np.roll(height,-1,axis=1)-np.roll(height,1,axis=1))*.6
    dy=(np.roll(height,-1,axis=0)-np.roll(height,1,axis=0))*.6
    normals=np.stack([-dx,dy,np.ones_like(dx)],axis=-1)
    normals/=np.linalg.norm(normals,axis=-1,keepdims=True)
    png(OUT/f'{kind}_normal.png',normals*.5+.5)
    # Correct periodic textures need adjacent boundary samples, not duplicated edges.
    seam = np.concatenate([np.abs(color[:,0]-color[:,-1]).ravel(),np.abs(color[0]-color[-1]).ravel()])
    interior=np.concatenate([np.abs(np.diff(color,axis=0)).ravel(),np.abs(np.diff(color,axis=1)).ravel()])
    metrics[kind]={'size':N,'boundary_gradient_mean':float(seam.mean()),'interior_gradient_mean':float(interior.mean()),'periodic_lattice':True}
    assert seam.mean() < interior.mean()*1.6, f'{kind}: boundary discontinuity'
    if kind=='grass':
        preview = np.tile(color,(3,3,1))
        target=ROOT/'docs/art/terrain'
        target.mkdir(parents=True,exist_ok=True)
        png(target/'grass-repeat-3x3.png',preview)
(OUT/'manifest.json').write_text(json.dumps({'generator_seed':83017,'world_tile_metres':8,'tiles':metrics},indent=2)+'\n')
print('TERRAIN_TILES_READY',json.dumps(metrics))
