"""Build courier sprites, portrait and mountain trail marker. Run with Python 3 and Pillow."""
from pathlib import Path

from PIL import Image, ImageDraw

root = Path(__file__).resolve().parents[1] / "content/Base/assets"
root.mkdir(parents=True, exist_ok=True)
def rect(x, y, w, h, c):
    d.rectangle((x,y,x+w-1,y+h-1), fill="#"+c)
def poly(c,*p):
    d.polygon(p,fill="#"+c)
def line(c,*p):
    d.line(p,fill="#"+c)
def oval(x,y,w,h,c):
    d.ellipse((x-w,y-h,x+w,y+h),fill="#"+c)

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

def character_sheet(role):
    global d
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
            if role == "Roadworker":
                # Leather work coat, yellow safety hat and belt buckle.
                rect(4,17,8,8,"8f462b")
                rect(5,18,3,5,"c67935")
                for arm in (3,11):
                    rect(arm,19,2,4,"b45b24")
                rect(3,23,11,3,"462937")
                rect(7,23,3,2,"ffc855")
                rect(1,4,13,5,"ffc23a")
                rect(6,3,3,5,"ffe080")
                rect(1,8,14,2,"99512b")
                rect(6,6,4,3,"463645")
                rect(7,6,2,2,"fffbe1")
            if role == "Cook":
                # Linen apron, double row of buttons and a folded white toque.
                rect(4,17,8,9,"ffe4af")
                rect(3,24,11,2,"955046")
                for arm in (3,11):
                    rect(arm,19,2,4,"fff4d1")
                for column in (6,9):
                    for row_y in (19,22):
                        rect(column,row_y,1,1,"442435")
                for xc in (4,8,11):
                    oval(xc,4,4,4,"413345")
                for xc in (4,8,11):
                    oval(xc,4,3,3,"fffbe4")
                rect(2,6,12,4,"725354")
                rect(3,6,10,3,"f4dbb0")
                rect(4,6,6,2,"fff7d7")
            if row==3:
                s=s.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
            sprites.paste(s,(frame*16,row*32))
    return sprites

character_sheet("Courier").save(root/"visitor.png")
(root/"Guests").mkdir(exist_ok=True)
for guest in ("Roadworker", "Cook"):
    character_sheet(guest).save(root/"Guests"/(guest+".png"))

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
