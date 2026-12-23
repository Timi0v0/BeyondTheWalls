"""Original 16 px tile artwork for the spring camp. No inputs or game files needed."""
from argparse import ArgumentParser
from math import cos, sin, pi
from pathlib import Path
from random import Random

from PIL import Image, ImageDraw


ASSETS = Path(__file__).resolve().parents[1] / "content/Base/assets"
INK = "#382333"
WOOD = ("#482436", "#6f3627", "#9e4b25", "#c96e2d", "#e9973c", "#ffcd68", "#ffe999")
STEEL = ("#342334", "#514152", "#786374", "#a58a88", "#d6ba9d", "#f7dfb3")
RED = ("#5e2431", "#a22423", "#da3322", "#ff6332", "#ffab53")
SHADOW = (40, 24, 48, 86)


class Pixels:
    def __init__(self, w, h):
        self.image = Image.new("RGBA", (w, h))
        self.draw = ImageDraw.Draw(self.image)

    def box(self, color, x, y, width=1, height=1):
        self.draw.rectangle((x, y, x+width-1, y+height-1), fill=color)

    def oval(self, color, x, y, rx, ry):
        self.draw.ellipse((x-rx, y-ry, x+rx, y+ry), fill=color)

    def line(self, color, *coords):
        self.draw.line(coords, fill=color)

    def poly(self, color, *coords):
        self.draw.polygon(coords, fill=color)


def sheet(*parts, columns=None):
    """Pack fixed-size cells in row-major order without scaling or gutters."""
    columns = columns or len(parts)
    w, h = parts[0].image.size
    assert len(parts) % columns == 0
    out = Pixels(w*columns, h*(len(parts)//columns))
    for i, part in enumerate(parts):
        assert part.image.size == (w, h)
        out.image.paste(part.image, (i % columns*w, i//columns*h))
    return out


def flag():
    # Align the pole with the ridge at x45 when placed two tiles east.
    p = Pixels(32, 32)
    p.box(INK, 12, 8, 3, 24)
    p.box(WOOD[4], 13, 9, 1, 23)
    p.oval(INK, 13, 8, 2, 2)
    p.box(WOOD[5], 12, 7, 2, 2)
    p.poly(INK, 15,9, 20,9, 25,11, 31,10, 27,15, 31,19, 24,20, 18,18, 15,19)
    p.poly(RED[1], 15,10, 20,10, 25,12, 29,11, 25,15, 29,18, 24,19, 18,17, 15,18)
    p.poly(RED[2], 15,10, 19,10, 25,12, 28,12, 24,15, 26,17, 20,15, 15,16)
    p.box(RED[3], 16,10,4,2)
    p.box(RED[4], 16,10,2)
    p.box(WOOD[5], 13, 18, 2, 1)
    return p


def tent():
    p = Pixels(128, 80)
    p.oval(SHADOW, 65,73,61,6)
    # Canvas ridge, bright upper roof and a reinforced lower skirt.
    p.poly(INK, 5,71, 45,4, 93,4, 124,72, 68,74, 6,73)
    p.poly("#af552c", 46,6, 92,6, 121,70, 72,71)
    p.poly("#e48b3b", 46,6, 92,6, 117,62, 89,63, 70,69)
    p.poly("#ffbf57", 46,6, 92,6, 116,60, 73,62)
    p.poly("#ffe29a", 47,6, 92,6, 114,54, 70,55)
    p.poly("#fff3c4", 49,7, 90,7, 109,47, 83,51, 74,48, 67,49)
    for x in (47, 62, 78, 92):
        dest = x+29 if x>47 else 75
        p.line("#c97339", x,6, dest,69)
        p.line("#ffe191", x-1,7, dest-1,66)
        p.poly("#a54c2c", dest-2,69, dest-3,60, dest+1,69)
    p.line("#853831", 74,69, 120,68)
    p.line("#fff4c4", 48,6, 91,6)
    # Entrance, inner lining and folded flaps.
    p.poly(INK, 4,72, 45,3, 78,73)
    p.poly("#e3973e", 7,70, 45,7, 75,71)
    p.poly("#ffda77", 10,68, 45,8, 69,65)
    p.poly("#fff0a9", 13,63, 45,8, 35,47)
    p.poly("#ffb447", 47,17, 56,45, 71,68, 60,69)
    p.poly("#923e26", 19,71, 45,16, 64,71)
    p.poly("#4f2631", 21,71, 45,19, 60,72)
    p.poly("#261e30", 26,72, 44,30, 55,71)
    p.line("#fff3bc", 22,62, 43,16, 40,32, 27,57)
    p.line("#ce722a", 11,68, 20,67, 33,48)
    p.line("#ffda72", 47,19, 52,43, 65,64)
    p.line("#782f25", 6,71, 18,71, 28,55)
    p.line("#773525", 58,62, 63,70, 74,70)
    p.box(INK,44,0,3,4)
    p.box(WOOD[4],45,0,1,4)
    p.box(INK,43,3,5,5)
    p.box(WOOD[4],44,4,3,2)
    for x,y,start in ((2,71,44),(78,74,46),(125,70,93)):
        p.line(INK, start,5, x,y-4)
        p.line(WOOD[2], start,6, x,y-3)
        p.box(INK, x-2,y-5,5,9)
        p.box(WOOD[3], x-1,y-4,2,7)
        p.box(WOOD[5], x-1,y-4,3,2)
        p.box(WOOD[1], x-1,y-2,3,1)
    return p


def timber(p, x, y, w, h, vertical=False):
    """Bevel and grain shared by the camp carpentry."""
    p.box(INK,x,y,w,h)
    p.box(WOOD[1],x+1,y+1,w-2,h-2)
    p.box(WOOD[2],x+1,y+1,w-3,h-3)
    p.box(WOOD[3],x+1,y+1,2 if vertical else w-3,h-3 if vertical else 2)
    p.box(WOOD[4],x+1,y+1,1 if vertical else w-4,h-4 if vertical else 1)
    p.box(WOOD[5],x+1,y+1,min(w-3,5),1)
    if vertical:
        p.line(WOOD[3], x+3,y+3, x+3,y+h//2)
    elif w > 14:
        for offset in range(7,w-6,11):
            p.box(WOOD[1],x+offset,y+h-3,4)
            p.box(WOOD[4],x+offset+1,y+2,3)


def kitchen():
    """Six by four tiles, facing south, with a striped awning and copper soup pot."""
    p = Pixels(96, 64)
    teal = ("#16363b", "#18514a", "#208473", "#4eb791", "#90d2a2")
    ivory = ("#873f2e", "#cc753a", "#f1ac51", "#ffda84", "#fff1ba")
    p.oval(SHADOW,48,59,46,4)
    for x in (8,81):
        timber(p,x,13,7,48,True)
        p.box(STEEL[0],x,54,7,4)
        p.box(STEEL[3],x+1,55,5,1)
    # Slatted back wall, shelves of jars and bottles.
    p.box(INK,15,20,66,29)
    for x in range(15,81,6):
        p.box(WOOD[1],x,21,5,23)
        p.box("#572335",x,22,1,19)
    for x,col in ((19,teal),(26,RED),(61,ivory),(68,teal),(74,RED)):
        p.box(INK,x,32,6,9)
        p.box(col[2],x+1,33,4,7)
        p.box(col[4],x+1,34,1,4)
        p.box(WOOD[4],x+1,31,4,2)
        p.box(ivory[3],x+1,36,4,2)
    timber(p,13,40,70,5)
    for x in range(11,84,9):
        timber(p,x,45,10,14,True)
    timber(p,8,56,80,5)
    timber(p,4,43,88,6)
    for x in (10,82):
        p.box(STEEL[0],x,45,2,2)
        p.box(STEEL[4],x,45)
    # Alternating canvas panels. Each scallop has its own shaded underside.
    p.poly(INK,12,3,82,3,94,20,94,25,1,25,1,20)
    for i in range(9):
        colors = teal if i%2==0 else ivory
        x,top = 3+i*10, 14+i*7.5
        p.poly(colors[3],top,5,top+7.5,5,x+9,20,x,20)
        p.line(colors[2],top,6,x,20)
        p.line(colors[4],top+1,6,x+1,18)
        p.oval(INK,x+4,23,5,5)
        p.oval(colors[1],x+4,23,4,4)
        p.oval(colors[2],x+4,22,4,4)
        p.box(colors[3],x,21,9,2)
        p.box(colors[4],x,19,9)
    timber(p,11,2,74,4)
    # Lanterns with tied tassels.
    for x in (10,85):
        p.line(INK,x,24,x,37)
        p.box(RED[2],x-1,36,3,4)
        for r,c in ((5,INK),(4,RED[1]),(3,RED[3])):
            p.oval(c,x,31,r,r+1)
        p.box(ivory[4],x-1,29,2,5)
        p.box(WOOD[5],x-2,26,5)
        p.box(WOOD[5],x-2,36,5)
    # Kettle, handles, broth, steam and bowls on the counter.
    for x in (33,62):
        p.oval(INK,x,37,4,3)
        p.oval(WOOD[4],x,37,2,1)
    for r,c in ((14,INK),(13,RED[0]),(12,WOOD[2]),(10,WOOD[3])):
        p.oval(c,47,37,r,8 if r==14 else 7)
    p.box(WOOD[5],38,37,3,4)
    p.box(WOOD[4],42,38,2,4)
    for rx,ry,c in ((15,5,INK),(14,4,ivory[3]),(12,3,WOOD[1]),(11,2,RED[3])):
        p.oval(c,47,33,rx,ry)
    for x in (40,45,52):
        p.box(teal[3],x,33,3)
        p.box(ivory[4],x+1,32,2)
    p.line(INK,54,33,60,23,62,23,56,33)
    p.line(WOOD[4],55,32,61,23)
    for x in (41,48):
        p.line("#fff4cc",x,29,x-2,26,x+1,23,x,21)
    for x in (21,73):
        p.oval(INK,x,43,7,4)
        p.oval(ivory[3],x,43,6,3)
        p.oval(ivory[4],x,42,6,2)
        p.oval(WOOD[2],x,42,4,1)
    return p


def crate():
    p = Pixels(32,32)
    p.oval(SHADOW,16,28,15,3)
    p.poly(INK, 1,8, 8,1, 30,1, 30,23, 23,30, 1,30)
    p.poly(WOOD[3], 3,8, 8,2, 28,2, 22,8)
    for y in (3,5,7):
        p.box(WOOD[2],11-y,y,18)
    p.line(WOOD[5], 3,8, 9,2, 28,2, 22,8)
    p.poly(WOOD[1], 23,9, 29,3, 29,22, 23,28)
    p.line(WOOD[3], 24,10, 28,6, 28,21, 24,25)
    p.box(WOOD[1],2,9,20,20)
    for x in (3,8,13,18):
        p.box(WOOD[2],x,10,4,16)
        p.box(WOOD[3],x,12,1,13)
    for x in (1,19):
        timber(p,x,9,5,20,True)
    for y in (8,25):
        timber(p,1,y,23,5)
        for x in (3,21):
            p.box(INK,x,y+2)
    p.poly(WOOD[1], 5,22, 17,12, 19,13, 19,16, 8,25, 5,25)
    p.line(WOOD[5],5,22,17,12)
    p.line(WOOD[3],5,23,18,12)
    p.line(WOOD[3],5,24,18,13)
    return p


def blanket(blue):
    p = Pixels(32,16)
    colors = ("#21314f","#275385","#367ec1","#75c8df") if blue else RED[:4]
    p.oval(SHADOW,15,13,15,2)
    p.box(INK,7,1,18,14)
    p.oval(INK,24,7,7,7)
    p.oval(colors[1],24,7,6,6)
    p.box(colors[1],7,2,18,12)
    p.box(colors[2],8,2,18,7)
    p.box(colors[3],9,3,17,2)
    p.box(colors[0],8,12,18,2)
    for x in (13,23):
        p.line(WOOD[1], x,2, x+2,5, x+2,10, x,13)
        for a in (1,2):
            p.line("#ffd786", x+a,2, x+a+2,5, x+a+2,10, x+a,13)
        p.box("#fff7bd",x+2,4,2,2)
    for i,c in enumerate((INK,colors[3],colors[1],colors[0],colors[2],colors[3],colors[0])):
        p.oval(c,7,8,7-i,7-i)
    return p


def noticeboard(posted):
    p = Pixels(64,48)
    p.oval(SHADOW,32,44,30,3)
    for x in (4,53):
        timber(p,x,9,7,38,True)
        p.box(WOOD[1],x+1,36,4,2)
    p.box(INK,9,10,46,27)
    for y in range(12,35,4):
        p.box(WOOD[1],10,y,44,3)
        p.box(WOOD[2],10,y,44,1)
    timber(p,8,32,48,5)
    if posted:
        for x,y,w,h in ((13,17,10,12),(41,16,10,12),(25,15,14,17)):
            p.box("#4f2730",x+1,y+1,w,h)
            p.box("#dc9651",x,y,w,h)
            p.box("#ffdfa0",x,y+1,w-1,h-2)
            p.box("#fff1b9",x+1,y+1,w-3,h-4)
            for i in (4,6,8):
                p.box("#c08a5b",x+2,y+i,w-4-(i%3))
            p.box(INK,x+w//2-1,y,2,2)
            p.box("#ffad41",x+w//2-1,y)
        p.poly(RED[0],30,27, 34,27, 35,34, 32,32, 29,34)
        p.oval(RED[0],32,27,3,3)
        p.oval(RED[2],32,27,2,2)
        p.box(RED[4],31,26,2)
    p.poly(INK,0,12, 7,0, 56,0, 63,12, 63,15, 0,15)
    for i in range(3):
        y=1+i*4
        left=7-2*i
        p.poly(STEEL[1],left,y, 63-left,y, 65-left,y+3, left-2,y+3)
        for x in range(left,63-left,10):
            w=min(9,63-left-x)
            p.box(STEEL[2],x,y,w,2)
            p.box(STEEL[3],x,y,max(1,w-2))
            p.box(STEEL[4],x,y,min(w,3))
            p.box(STEEL[0],x-1,y+1,1,2)
    p.box(WOOD[3],2,13,60)
    p.box(WOOD[1],2,14,60)
    return p


def table():
    p=Pixels(96,48)
    p.oval(SHADOW,48,42,47,5)
    for x in (5,83):
        timber(p,x,28,8,18,True)
        end=x+13 if x<40 else x-6
        p.line(WOOD[1], x+4,39, end,30)
        p.line(WOOD[2], x+4,38, end,29)
    timber(p,1,25,94,7)
    for y in (14,19,24):
        timber(p,1,y,94,6)
    for x in (20,76):
        p.oval(WOOD[1],x+2,24,10,3)
        p.oval(INK,x,21,9,6)
        p.oval("#cd7f42",x,21,8,5)
        p.oval("#ffdf97",x,20,8,5)
        p.oval("#fff6bf",x,19,8,4)
        p.oval("#a6411c",x,19,7,3)
        p.oval("#f77d20",x,20,6,2)
        p.box("#ffcd3c",x-4,19,2)
        p.box("#ffee72",x,20,3)
    p.oval(WOOD[1],49,23,13,3)
    for i in range(2):
        p.draw.arc((39+i,1+i,56-i,17),180,360,fill=INK)
    p.poly(INK,54,15, 62,12, 63,10, 68,10, 68,13, 57,22)
    p.line("#538fc1", 56,17, 64,12, 67,12)
    p.oval(INK,47,16,11,9)
    p.oval("#1a436a",47,16,10,8)
    p.oval("#306fab",46,15,9,7)
    p.oval("#65acd6",42,15,3,5)
    p.box("#cbf6ff",41,14,2,4)
    p.oval(INK,47,10,9,3)
    p.oval("#7fccef",47,10,8,2)
    p.box("#e4faff",41,10,4)
    p.oval(INK,47,7,3,2)
    p.box("#4491bd",46,6,2,2)
    return p


def fire(frame):
    p = Pixels(48,32)
    p.oval(SHADOW,24,23,23,8)
    p.oval(INK,23,21,20,8)
    p.oval("#80332b",23,21,15,5)
    for i in range(12):
        a = i*pi/6
        x,y = round(23+18*cos(a)), round(21+6*sin(a))
        p.oval(STEEL[0],x,y,5,4)
        p.oval(STEEL[2],x,y,4,3)
        p.oval(STEEL[4],x-1,y-1,3,2)
        p.box(STEEL[5],x-2,y-2,3)
        p.box(STEEL[3],x+2,y+1,2)
    p.oval(INK,23,20,12,4)
    for x in (15,18,22,26,29):
        p.box(RED[2+(x+frame)%2],x,21,2,1)
    # Fixed ring, rising sparks and alternating tongues of flame.
    peak=(22,25,24,20)[frame]
    left=(9,12,10,6)[frame]
    right=(10,7,12,13)[frame]
    p.poly("#a62921", 15,21, 13,left, 18,14, peak,2+frame%3, 27,13,
           32,right, 32,18, 29,22, 23,23)
    p.poly("#f45119", 16,20, 15,left+3, 19,16, peak,6+frame%3,
           26,15, 30,right+4, 29,20, 26,22, 20,22)
    p.poly("#ffa51b", 18,20, 18,16, 21,17, peak,10+frame%2, 26,18, 28,15, 27,21, 21,22)
    p.poly("#fff380", 20,20, 23,14+frame%3, 26,20, 24,22, 21,22)
    p.box(RED[3], 17+frame,7-frame*2,1,2)
    p.box(RED[2], 30-frame,4+frame)
    return p


def fence(post_only):
    p=Pixels(16 if post_only else 32,32)
    for y in (11,20):
        timber(p,0,y,8 if post_only else 32,7)
        for x in ((0,) if post_only else (0,31)):
            for i,c in enumerate((WOOD[4],WOOD[3],WOOD[2],WOOD[2],WOOD[1])):
                p.box(c,x,y+1+i)
    timber(p,4,5,8,26,True)
    p.box(WOOD[4],5,6,6,4)
    p.box(WOOD[5],5,6,5,2)
    for y in (14,23):
        p.box(INK,7,y,2,2)
        p.box(STEEL[4],7,y)
    return p


def sign():
    p=Pixels(16,32)
    timber(p,5,1,6,31,True)
    p.poly(RED[0], 9,1, 15,3, 13,5, 15,7, 9,8)
    p.poly(RED[2], 9,2, 14,3, 12,5, 13,6, 9,7)
    timber(p,0,9,16,14)
    p.box(WOOD[5],2,11,12,9)
    p.box(RED[1],3,14,7,3)
    p.poly(RED[1],8,11, 13,15, 8,19)
    p.box(RED[2],3,14,7)
    return p


LEAVES = ("#173536","#20523f","#316c3c","#568d31","#80af2c","#aecf36","#e0ec63","#fff79a")
BLOOM = ("#48263a","#752d46","#a44158","#d35566","#ec7277","#ff9b8b","#ffceaf","#fff1d4")
NEEDLES = ("#152e39","#17504a","#206b50","#348c4d","#61ac42","#92c63f","#bfdb59")


def trunk(p):
    p.oval(SHADOW,32,74,24,5)
    p.poly(INK,21,77, 26,69, 27,43, 39,43, 39,69, 45,76, 36,74, 32,78, 29,74)
    p.poly(WOOD[1],24,75, 28,68, 29,49, 37,48, 37,69, 41,74, 34,72, 32,76, 30,72)
    p.line(WOOD[3],26,73, 30,67, 30,56)
    p.line(WOOD[2],32,74, 33,68, 33,60)


def crown(p, rng, cx, cy, rx, ry, colors):
    # Each leaf cluster has a dark underside and a few stepped sunlit tips.
    for j in range(36):
        a = j*2*pi/36
        x, y = cx+round(rx*cos(a)), cy+round(ry*sin(a))
        p.oval(colors[0],x,y,rng.randint(4,6),rng.randint(4,6))
    p.oval(colors[2],cx,cy,rx+2,ry+2)
    p.oval(colors[3],cx-2,cy-4,rx-3,ry-3)
    lobes = [(0,0,1),(-7,-3,1),(7,1,1),(2,-6,1),(-2,7,0)]
    for k in range(17):
        a = k*2*pi/17
        lobes.append((round(rx*cos(a)),round(ry*sin(a)),0))
    for k in range(10):
        a = k*2*pi/10
        lobes.append((round(rx*.55*cos(a)),round(ry*.55*sin(a)),1))
    for dx,dy,light in sorted(lobes,key=lambda t:-t[1]):
        x,y=cx+dx,cy+dy
        base = min(4,max(1,round(2.4-dy/ry-dx/rx*.6)+light))
        p.oval(colors[base],x,y,5,5)
        p.oval(colors[base+1],x-1,y-1,3,3)
        for _ in range(6):
            xx=x+rng.randint(-4,2)
            yy=y+rng.randint(-4,1)
            p.box(colors[base+rng.choice([0,1,1,2])],xx,yy,2,2)
        p.box(colors[base+2],x-2,y-3,3,2)
        if base>=3:
            p.box(colors[base+3],x-3,y-3,2)


def broadleaf(pink):
    p = Pixels(64,80)
    trunk(p)
    for x in (14,49):
        for i in range(5):
            p.line(INK if i in (0,4) else WOOD[1], x,46+i, 32,63+i)
    crown(p,Random(106+pink),32,33,25,23,BLOOM if pink else LEAVES)
    return p


def fir():
    p=Pixels(64,80)
    trunk(p)
    rng=Random(90)
    for width,base,top in ((30,64,29),(26,51,16),(20,37,7),(13,23,1)):
        for j in (3,-3,2,-2,1,-1,0):
            x = 32+round(j*width/3.35)
            y = base-abs(j)*2+rng.randint(-1,1)
            w=max(3,width//4)
            for k,c in enumerate(NEEDLES[:5]):
                h=y-(0,2,4,6,9)[k]
                mid=32+round((x-32)*.54)
                a,b = max(0,x-w+k), min(63,x+w-k)
                if j>0 and k==4:
                    continue
                p.poly(c, 32,top+k, mid+w,(top+h)//2+2, b,h-4, x,h,
                       a,h-3, mid-w,(top+h)//2+1)
            if j<=0:
                p.line(NEEDLES[5], x-1,y-10, 32+round((x-32)*.62),(top+y)//2)
                p.box(NEEDLES[5], x-2,y-10,3,2)
        p.line(NEEDLES[6],31,top+3,29,top+9,27,top+10)
    return p


def rocks():
    p=Pixels(48,32)
    p.oval(SHADOW,24,27,23,4)
    p.poly(INK,4,22, 6,12, 15,4, 28,3, 37,12, 39,23, 34,28, 9,28)
    p.poly(STEEL[2],6,22, 8,12, 15,6, 27,5, 35,13, 37,22, 32,26, 10,26)
    p.poly(STEEL[3],6,21, 8,13, 17,6, 26,5, 31,12, 22,15, 19,24, 12,24)
    p.poly(STEEL[4],8,17, 9,12, 17,6, 26,5, 26,9, 13,13, 11,18)
    p.line(STEEL[1],32,14, 27,17, 24,25)
    for x,y in ((15,7),(20,5),(25,6),(27,8),(13,9)):
        p.oval(LEAVES[3],x,y,3,2)
        p.box(LEAVES[5],x-2,y-1,4)
    for x,y in ((6,24),(39,23),(32,27)):
        for i,c in enumerate((INK,STEEL[2],STEEL[3],STEEL[4])):
            p.oval(c,x,y-i//2,5-i,4-i)
    return p


def tuft(kind):
    p=Pixels(16,16)
    for i,(x,y) in enumerate(((3,8),(11,6),(7,4))):
        p.line(LEAVES[2],x,y, x,13, x-3,10)
        p.line(LEAVES[3],x+1,14, x+4,9, x+2,10)
        p.box(LEAVES[6],x-2,9,2)
        if kind:
            c=("#fffde0" if kind==1 else "#ffe755")
            p.oval(LEAVES[3],x,y+1,2,2)
            p.box(c,x-2,y,5,2)
            p.box(c,x,y-2,2,5)
            p.box("#f39727",x,y,2,2)
    return p


def ground(grass, variant):
    p = Pixels(16,16)
    rng = Random(77+variant+grass*100)
    colors = (("#f1b467","#eca85c","#f8bf70","#ffd484","#de9450") if not grass else
              ("#9ec744","#91bb3c","#aed34f","#c6dc50","#79ab38"))
    p.box(colors[0],0,0,16,16)
    for i in range(17):
        x,y=rng.randrange(16),rng.randrange(16)
        p.box(rng.choice(colors[1:3]),x,y,rng.randint(1,4),rng.randint(1,2))
    if variant>2:
        for i in range(variant-2):
            x,y=rng.randrange(2,14),rng.randrange(3,15)
            p.box(colors[4],x,y,2)
            p.box(colors[3],x-1,y-1,2)
            if grass:
                p.line(colors[4],x,y,x+1,y-2)
    if not grass and variant==7:
        for x,y in ((5,7),(11,9)):
            p.oval("#ce8149",x,y,3,1)
            p.oval("#ebb774",x,y-1,2,1)
            p.box("#ffdf9a",x-1,y-2,2)
    return p


def edge(mask):
    """Corner mask NW=1 NE=2 SE=4 SW=8. Keep boundary samples consistent."""
    p = Pixels(16,16)
    meadow, soil = ground(True,4).image, ground(False,2).image
    for y in range(16):
        for x in range(16):
            weights=((15-x)*(15-y),x*(15-y),x*y,(15-x)*y)
            value=sum(v for i,v in enumerate(weights) if mask & (1<<i))
            if 0<x<15 and 0<y<15:
                value+=((x*41+y*61+x*y*5)%39)-19
            c=meadow if value>=112 else soil
            p.box(c.getpixel((x,y)),x,y)
            if 112<=value<129:
                p.box("#8caa36",x,y)
            elif 96<value<112:
                p.box("#da904a",x,y)
    return p


def assets():
    return {
        "Buildings/Tent": tent(),
        "Buildings/Kitchen": kitchen(),
        "Decorations/Pennant": flag(),
        "Decorations/Crate": crate(),
        "Decorations/Bedrolls": sheet(blanket(False),blanket(True)),
        "Decorations/Table": table(),
        "Decorations/NoticeBoard": sheet(noticeboard(False),noticeboard(True)),
        "Decorations/Campfire": sheet(*(fire(i) for i in range(4))),
        "Decorations/Sign": sign(),
        "Decorations/Fence": fence(False),
        "Decorations/FenceEnd": fence(True),
        "Tilesheets/Trees": sheet(fir(),broadleaf(False),broadleaf(True)),
        "Tilesheets/Boulder": rocks(),
        "Tilesheets/Meadow": sheet(*(tuft(i) for i in range(3))),
        "Tilesheets/Ground": sheet(*(ground(grass,i) for grass in (False,True)
                                      for i in range(8)),columns=8),
        "Tilesheets/Edges": sheet(*(edge(mask) for mask in range(16)),columns=4),
    }


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true",
                        help="Compare installed PNG pixels with source without writing")
    args = parser.parse_args()
    art = assets()
    for key, sprite in art.items():
        path = (ASSETS / key).with_suffix(".png")
        im = sprite.image
        if args.check:
            with Image.open(path) as found:
                if (found.mode, found.size, found.tobytes()) != (im.mode, im.size, im.tobytes()):
                    raise SystemExit(f"Out of date: {path}")
        else:
            path.parent.mkdir(parents=True, exist_ok=True)
            im.save(path)
    print(f"{len(art)} camp sheets {'verified' if args.check else 'written'}")


if __name__ == "__main__":
    main()
