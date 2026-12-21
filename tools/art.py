"""Build original pixel art for the preview. Run with Python 3 and Pillow."""
from pathlib import Path
from random import Random
from PIL import Image, ImageDraw

root = Path(__file__).resolve().parents[1] / "content/Base/assets"
root.mkdir(parents=True, exist_ok=True)
rng = Random(941)
r = rng.randint
W, H = 36, 24
canvas = Image.new("RGBA", (W*16, H*16), "#83ac50")
d = ImageDraw.Draw(canvas)
def rect(x, y, w, h, c):
    d.rectangle((x,y,x+w-1,y+h-1), fill="#"+c)
def poly(c,*p):
    d.polygon(p,fill="#"+c)
def line(c,*p):
    d.line(p,fill="#"+c)
def oval(x,y,w,h,c):
    d.ellipse((x-w,y-h,x+w,y+h),fill="#"+c)

# Grass, a fork in the path and the gravel around the cooking area.
for i in range(4900):
    x,y=r(0,575),r(0,383)
    rect(x,y,r(1,5),r(1,3),rng.choice(["79a34b","91b555","8cb450","78a349"]))
for y in range(85,384):
    for x in range(70,505):
        if ((x-299)/172)**2+((y-198)/58)**2 < 1+r(-10,10)/100 or (y>210 and abs(x-296)<r(22,27)):
            c=rng.choices(["dcb775","cf9e60","f0c981","dfb974"],[60,5,8,27])[0]
            rect(x,y,1,1,c)
for i in range(750):
    x,y=r(0,575),r(0,383)
    if canvas.getpixel((x,y))[1]<182 and canvas.getpixel((x,y))[0]<170:
        line("48834a",x-2,y-2,x,y,x+2,y-3)
        if i%4==0:
            rect(x-1,y-4,3,2,rng.choice(["fff1ba","f5ab5d","c5def1"]))
            rect(x,y-5,1,1,"fff8d9")

def pine(x,y,s):
    oval(x,y,s,4,"48704a")
    rect(x-4,y-26,9,26,"3f3535")
    rect(x-2,y-28,3,27,"99643c")
    for i in range(4):
        w=s-i*3
        b=y-10-i*12
        for j,c in enumerate(["223f40","2b604f","3e8054","669955"]):
            h=b-j*3
            a=max(3,w-j*2)
            poly(c,x,h-w-11,x-a,h-2,x-a//2,h-4,x-a//3,h,x,h-2,x+a//2,h,x+a//2,h-4,x+a,h-2)
        line("9cba54", x-2,b-w-5, x-w//2,b-w//2-6)
    for i in range(9):
        rect(x+r(-s//2,s//2),y-r(16,47),2,2,"417e48")

for y in (40,65,89,113,144,178,213,249,280,315,348,393):
    for x in range(0,605,27):
        if y<=89 or x<85 or x>482 or (y>340 and abs(x-297)>60):
            pine(x+r(-6,6), y+r(-6,5),r(17,23))

def fence(x,y,n):
    for z in (0,8):
        rect(x,y-17+z,n*16,6,"58392d")
        rect(x,y-16+z,n*16,3,"bd7a43")
        rect(x,y-16+z,n*16,1,"e5ad67")
    for p in range(x,x+n*16+1,16):
        rect(p-3,y-21,7,22,"5f3d30")
        rect(p-2,y-20,5,18,"ab6339")
        rect(p-2,y-20,4,3,"efb875")
        rect(p-1,y-16,2,2,"683b2d")

fence(96,105,24)
fence(98,328,10)
fence(337,328,9)

def tent(x,y):
    oval(x+8,y,59,6,"648944")
    for c,inset in [("513334",0),("ae623e",2),("e0a05e",5)]:
        poly(c,x-48+inset,y-inset,x-9,y-63+inset,x+32,y-63+inset,x+63-inset,y-inset)
    poly("fff0bf",x-8,y-60,x+30,y-60,x+52,y-14,x+21,y-14)
    poly("f6c171",x-9,y-60,x+19,y-5,x-43,y-5)
    poly("5d3937",x-9,y-49,x+9,y,x-32,y)
    poly("2e2c33",x-8,y-40,x+6,y,x-24,y)
    for i in (0,15,31):
        line("a8563a",x-10+i,y-62,x+20+i,y-2)
    line("80432c",x-9,y-66,x-55,y-1)
    rect(x-10,y-84,3,24,"593831")
    poly("9d3332",x-7,y-82,x+17,y-78,x+10,y-74,x+13,y-69,x-7,y-72)
    rect(x-6,y-81,9,3,"f47446")
    for i in (-56,19,61):
        rect(x+i,y-6,3,9,"533536")
tent(207,164)
tent(385,163)

def crate(x,y):
    rect(x,y,24,23,"583c32")
    rect(x+1,y+1,22,20,"ab623d")
    for a in (3,9,15):
        rect(x+a,y+7,4,13,"854431")
    rect(x+2,y+2,20,4,"e8a858")
    rect(x+2,y+7,20,1,"533532")
    line("f1b75c",x+2,y+19,x+20,y+8)
    line("d48b45",x+2,y+20,x+20,y+9)
for x,y in ((117,142),(126,162),(434,152),(415,157),(355,267),(379,269),(372,252)):
    crate(x,y)
# A cook fire and a wooden mess table.
for x in (186,247):
    rect(x,261,7,23,"523837")
rect(178,244,83,29,"53363a")
for y in range(246,270,6):
    rect(180,y,79,5,"b96c3b")
    rect(180,y,78,1,"edaa60")
for x in (195,237):
    oval(x,258,8,5,"79412b")
    oval(x,255,8,5,"ffecbf")
    oval(x,254,5,3,"db7432")
    rect(x+12,247,5,8,"593a36")
    rect(x+13,246,4,6,"f8ce71")
oval(297,238,23,10,"935934")
for a,b in [(-19,0),(19,0),(-10,-7),(10,-7),(-10,7),(10,7),(0,9),(0,-9)]:
    oval(297+a,238+b,6,4,"514044")
    oval(296+a,236+b,5,3,"b0a397")
poly("bd4133",285,238,284,221,291,227,295,207,301,220,309,216,307,237)
poly("ff8936",288,237,290,227,295,231,299,216,304,235)
oval(297,235,4,5,"ffe870")
# Extra transparent atlas slot for the Buildings collision layer.
atlas=Image.new("RGBA",(576,400))
atlas.paste(canvas)
atlas.save(root/"terrain.png")
def signpost():
    rect(6,7,4,25,"4b3027")
    rect(7,8,2,23,"b5733a")
    poly("852b31",8,1,15,4,12,7,15,9,8,10)
    line("f14c37",9,3,13,4,10,6,9,8)
    poly("593131",0,12,11,12,15,17,11,22,0,22)
    poly("efa651",1,13,10,13,14,17,10,20,1,20)
    poly("902f24",2,16,8,16,8,14,12,17,8,19,8,18,2,18)
sign=Image.new("RGBA",(16,32))
d=ImageDraw.Draw(sign)
signpost()
sign.save(root/"sign.png")
canvas.paste(sign,(320,304),sign)
atlas.paste(canvas)
atlas.save(root/"terrain.png")
def solid(x,y):
    return (x<6 or x>=30 or y<7 or (y>=20 and not 17<=x<=19)
            or (y<=10 and (7<=x<=16 or 20<=x<=28))
            or (11<=x<=16 and 15<=y<=17) or (17<=x<=19 and 14<=y<=15)
            or (22<=x<=25 and 16<=y<=18))
def layer(name,fn):
    tiles=[str(fn(x,y)) for y in range(H) for x in range(W)]
    return f'<layer name="{name}" width="{W}" height="{H}"><data encoding="csv">'+','.join(tiles)+'</data></layer>'
tmx=f"""<?xml version="1.0" encoding="UTF-8"?>
<map version="1.4" orientation="orthogonal" renderorder="right-down" width="{W}" height="{H}" tilewidth="16" tileheight="16">
<properties>
 <property name="Outdoors" value="T"/>
 <property name="Warp" value="17 22 Mountain 18 29 18 22 Mountain 18 29 19 22 Mountain 18 29"/>
</properties>
<tileset firstgid="1" name="camp" tilewidth="16" tileheight="16" tilecount="900" columns="36"><image source="terrain.png" width="576" height="400"/></tileset>
{layer('Back',lambda x,y:y*W+x+1)}
{layer('Buildings',lambda x,y:865 if solid(x,y) else 0)}
{layer('Front',lambda x,y:0)}
{layer('AlwaysFront',lambda x,y:0)}
</map>"""
(root/"camp.tmx").write_text(tmx,encoding="utf8")

# Courier. Ochre cap, teal jacket and a cross-body mail pouch.
sprites=Image.new("RGBA",(64,128))
for row in range(4):
    for frame in range(4):
        s=Image.new("RGBA",(16,32))
        d=ImageDraw.Draw(s)
        left,right=[(0,0),(-1,1),(0,0),(1,-1)][frame]
        for x,h in ((4,left),(9,right)):
            rect(x,24,4,7+h,"322735")
            rect(x,25,3,3,"545078")
            rect(x,29+h,3,1,"ac5b39")
        rect(3,16,10,10,"362837")
        rect(4,17,8,8,"237273")
        rect(5,17,5,6,"55ada0")
        rect(2,18,3,7,"392536")
        rect(3,19,2,4,"2d8882")
        rect(3,23,2,2,"f3aa71")
        rect(11,18,3,7,"392536")
        rect(11,19,2,4,"2d8882")
        rect(11,23,2,2,"f3aa71")
        line("723727",4,17,11,24)
        rect(8,22,6,5,"733526")
        rect(9,23,4,3,"eba453")
        rect(10,23,2,1,"ffe097")
        rect(4,15,8,3,"b44231")
        oval(7,10,6,6,"392436")
        oval(7,10,5,5,"813d33")
        if row!=2:
            shift=2 if row in (1,3) else 0
            rect(4+shift,10,8,5,"f8b87b")
            rect(5+shift,15,6,1,"df855e")
            for x in ([10] if shift else [5,10]):
                rect(x+shift,11,1,2,"312737")
            rect(6+shift,14,2,1,"b35843")
        oval(7,6,6,4,"623238")
        oval(7,6,5,3,"ed9534")
        rect(4,4,5,1,"ffcb58")
        rect(1,8,14,2,"a64b2a")
        rect(2,8,12,1,"ffe272")
        rect(9,5,3,3,"fff4b7")
        if row==3:
            s=s.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        sprites.paste(s,(frame*16,row*32))
sprites.save(root/"visitor.png")
face=Image.new("RGBA",(64,64))
d=ImageDraw.Draw(face)
poly("392536",3,63,7,54,19,47,42,47,58,54,63,63)
poly("287270",6,63,9,55,20,49,43,49,56,55,60,63)
poly("57b6a0",10,63,14,55,22,51,39,56,53,55,49,63)
oval(30,32,23,23,"402838")
oval(30,32,21,22,"753931")
for x in (13,18,43,49):
    oval(x,40,5,10,"4c2832")
    oval(x,38,3,10,"94462e")
poly("b5392d",15,51,35,58,48,48,42,59,27,63)
poly("ff7940",17,51,33,55,46,49,35,58,24,56)
oval(33,36,17,17,"c56c49")
oval(34,35,16,16,"f3ab71")
poly("ffcb88",21,32,27,26,48,28,48,41,42,47,34,49,25,43)
for x in (27,42):
    rect(x-3,29,7,2,"823835")
    rect(x-3,34,7,4,"fff4c4")
    rect(x-1,33,5,6,"432a39")
    rect(x,36,3,2,"824b32")
    rect(x-1,33,2,2,"fffde6")
    rect(x-4,40,6,2,"ef9161")
    line("522931",x-4,34,x,32,x+3,32)
line("a14432",33,45,36,46,40,44)
line("ca6740",36,39,37,41,35,41)
poly("5c2f31",13,23,27,21,21,37,20,44,16,34)
oval(29,18,24,16,"4b2933")
oval(29,18,22,14,"c16330")
oval(32,15,18,11,"f29e37")
line("ffce59",21,9,29,6,38,7,43,10)
poly("6b3430",7,20,40,16,60,21,57,26,24,26,10,31)
poly("ffa936",9,21,40,17,57,21,51,23,24,24,11,28)
line("ffdb68",11,22,36,18,51,20)
rect(34,10,10,8,"954027")
rect(35,11,8,6,"fff2c0")
line("cb7134",35,12,39,15,42,12)
face.save(root/"portrait.png")
