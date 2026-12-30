"""Generate a low-poly forklift OBJ/MTL for Unity without external packages."""
import math
from pathlib import Path

OUT = Path(__file__).parent
obj = []
verts = []
faces = []
groups = []
material = None

def begin(name, mat):
    global faces, material
    flush()
    faces = []
    groups.append((name, mat, len(verts)))
    material = mat

def flush():
    if groups and faces:
        n, m, start = groups[-1]
        groups[-1] = (n, m, start, faces[:])

def box(name, mat, center, size):
    begin(name, mat)
    x,y,z=center; a,b,c=(v/2 for v in size)
    base=len(verts)+1
    verts.extend([(x-a,y-b,z-c),(x+a,y-b,z-c),(x+a,y+b,z-c),(x-a,y+b,z-c),
                  (x-a,y-b,z+c),(x+a,y-b,z+c),(x+a,y+b,z+c),(x-a,y+b,z+c)])
    faces.extend([(base+i for i in f) for f in [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]])

def cylinder_x(name, mat, x, y, z, radius, depth, sides=12, inner=0):
    begin(name, mat); base=len(verts)+1
    for xx in (x-depth/2,x+depth/2):
        for rr in (radius,inner) if inner else (radius,):
            for i in range(sides):
                t=2*math.pi*i/sides; verts.append((xx,y+rr*math.cos(t),z+rr*math.sin(t)))
    if inner:
        # outer front/back, inner front/back, and tread walls
        for i in range(sides):
            j=(i+1)%sides
            faces.extend([(base+i,base+j,base+sides+j,base+sides+i),
              (base+2*sides+i,base+3*sides+i,base+3*sides+j,base+2*sides+j),
              (base+i,base+2*sides+i,base+2*sides+j,base+j),
              (base+sides+i,base+sides+j,base+3*sides+j,base+3*sides+i)])
    else:
        faces.extend([tuple(base+i for i in range(sides)),tuple(base+sides+i for i in reversed(range(sides)))])
        for i in range(sides):
            j=(i+1)%sides; faces.append((base+i,base+j,base+sides+j,base+sides+i))

def beam(name, mat, p1, p2, width, depth):
    dx,dy,dz=(p2[i]-p1[i] for i in range(3)); length=math.sqrt(dx*dx+dy*dy+dz*dz)
    # beam made as cube rotated from vertical around Y, adequate for the orange cab pillars
    ang=math.atan2(dx,dz); cx=(p1[0]+p2[0])/2; cy=(p1[1]+p2[1])/2; cz=(p1[2]+p2[2])/2
    begin(name,mat); base=len(verts)+1
    for yy in (-depth/2,depth/2):
        for xx,zz in [(-width/2,-length/2),(width/2,-length/2),(width/2,length/2),(-width/2,length/2)]:
            verts.append((cx+xx*math.cos(ang)+zz*math.sin(ang),cy+yy,cz-xx*math.sin(ang)+zz*math.cos(ang)))
    faces.extend([(base,base+3,base+2,base+1),(base+4,base+5,base+6,base+7),(base,base+1,base+5,base+4),(base+1,base+2,base+6,base+5),(base+2,base+3,base+7,base+6),(base+3,base,base+4,base+7)])

OR='Safety_Orange'; DK='Graphite'; RUB='Tire_Rubber'; SEAT='Seat_Charcoal'; HUB='Hub_Dark'
box('Chassis',OR,(-.05,0,.62),(2.5,1.22,.58))
box('Rear_Counterweight',OR,(-.95,0,.92),(.75,1.3,.8))
box('Front_Hood',OR,(.65,0,.91),(.85,1.24,.5))
box('Lower_Frame',DK,(.0,0,.38),(2.15,1.0,.16))
# wheels: two axles, one tire per side, ring mesh gives visible sidewall opening
for x,z,r in [(-.82,.48,.48),(.82,.43,.40)]:
    for side in (-1,1):
        y=side*.70
        cylinder_x('Rubber_Tire',RUB,x,y,z,r,.22,14,r*.48)
        cylinder_x('Wheel_Hub',HUB,x,y+side*.12,z,r*.48,.035,12)
        cylinder_x('Hub_Cap',DK,x,y+side*.145,z,r*.22,.04,10)
# operator footwell, seat, seat back, controls
box('Floor_Pan',DK,-.15, (1,1,1)) if False else None
box('Footwell',DK,(-.1,0,.86),(.95,.88,.13))
box('Seat_Base',SEAT,(-.55,0,1.12),(.48,.60,.16))
box('Seat_Cushion',SEAT,(-.57,0,1.23),(.52,.62,.18))
box('Seat_Back',SEAT,(-.79,0,1.49),(.18,.60,.60))
beam('Steering_Column',DK,(.28,0,1.0),(.05,0,1.43),.075,.075)
cylinder_x('Steering_Wheel',DK,.1,0,1.45,.17,.055,12)
# overhead guard: sturdy orange roof and four uprights, open sides
box('Overhead_Guard_Roof',OR,(-.28,0,2.38),(1.58,1.25,.18))
for y in (-.51,.51):
    beam('Guard_Rear_Pillar',OR,(-.88,y,1.15),(-.98,y,2.34),.14,.14)
    beam('Guard_Front_Pillar',OR,(.24,y,1.20),(.56,y,2.34),.14,.14)
# lift carriage and mast at the front (+X)
for y in (-.45,.45):
    box('Mast_Rail',DK,(1.47,y,1.52),(.18,.16,1.88))
box('Mast_Crossbar',DK,(1.49,0,.75),(.22,1.10,.20))
box('Lift_Carriage',DK,(1.68,0,1.01),(.22,1.05,.20))
for y in (-.39,.39):
    box('Fork_Tine',DK,(2.14,y,.43),(1.18,.16,.13))
    box('Fork_Heel',DK,(1.78,y,.57),(.18,.16,.40))
# safety amber beacons and small rear lights
for y in (-.48,.48):
    cylinder_x('Amber_Beacon',OR,-.55,y,2.51,.09,.10,10)

flush()
# Last begin already flushes previous mesh. Write grouped OBJ, one material per object.
lines=['# Low-poly forklift; meters; +X is forward; Z is up','mtllib Forklift.mtl']
for v in verts: lines.append('v %.5f %.5f %.5f'%v)
offset=0
for item in groups:
    if len(item)<4: continue
    name,mat,start,polys=item
    lines += ['o '+name,'usemtl '+mat]
    for f in polys: lines.append('f '+' '.join(str(i) for i in f))
(OUT/'Forklift.obj').write_text('\n'.join(lines)+'\n',encoding='utf-8')
materials={OR:(1.0,.39,.015),DK:(.105,.12,.15),RUB:(.035,.04,.05),SEAT:(.075,.085,.10),HUB:(.16,.18,.21)}
m=['# Forklift palette']
for n,c in materials.items(): m += ['newmtl '+n,'Ka %.3f %.3f %.3f'%c,'Kd %.3f %.3f %.3f'%c,'Ks 0.18 0.18 0.18','Ns 32','illum 2','']
(OUT/'Forklift.mtl').write_text('\n'.join(m),encoding='utf-8')
print('Wrote Forklift.obj and Forklift.mtl')
