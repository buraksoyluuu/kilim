# Uygulama simgesi (3x3 kilim karosu, bir karo yerinden çıkmış). Kullanım: cd Tools/icon && python3 c.py → C.png (1024)
from pat import *
import math
bg=radial_bg((40,54,98),(12,16,34),center=(0.5,0.4))
bg=tex_overlay(bg,0.35)
P=1480; x0=(S-P)//2; y0=(S-P)//2-10
panel=kilim_panel(P,P)
n=3; t=P//n; gap=14
canvas=bg.convert('RGBA')
lift=(2,2)  # tile index lifted (row,col) bottom-right
# shadow of whole board
board=Image.new('L',(S,S),0); bd=ImageDraw.Draw(board)
for r in range(n):
    for cc in range(n):
        if (r,cc)==lift: continue
        bd.rounded_rectangle([x0+cc*t+gap/2,y0+r*t+gap/2,x0+(cc+1)*t-gap/2,y0+(r+1)*t-gap/2],radius=26,fill=255)
sh=ImageChops.offset(board,0,30).filter(ImageFilter.GaussianBlur(40)).point(lambda v:int(v*0.7))
canvas.paste((0,0,0,255),(0,0),sh)
# empty slot
sx,sy=x0+lift[1]*t+gap/2, y0+lift[0]*t+gap/2
ImageDraw.Draw(canvas).rounded_rectangle([sx,sy,sx+t-gap,sy+t-gap],radius=26,fill=(10,14,30,255))
inner=Image.new('L',(S,S),0); ImageDraw.Draw(inner).rounded_rectangle([sx,sy,sx+t-gap,sy+t-gap],radius=26,fill=255)
ish=ImageChops.subtract(inner, ImageChops.offset(inner,0,24).filter(ImageFilter.GaussianBlur(14)))
canvas.paste((0,0,0,255),(0,0),ish.point(lambda v:int(v*0.6)))
# tiles
for r in range(n):
    for cc in range(n):
        if (r,cc)==lift: continue
        tile=panel.crop((cc*t+gap//2,r*t+gap//2,(cc+1)*t-gap//2,(r+1)*t-gap//2))
        m=Image.new('L',tile.size,0); ImageDraw.Draw(m).rounded_rectangle([0,0,tile.size[0]-1,tile.size[1]-1],radius=26,fill=255)
        # bevel
        hi,shd=bevel(m,10)
        tile.paste((255,240,215),(0,0),hi); tile.paste((0,0,0),(0,0),shd)
        canvas.paste(tile,(x0+cc*t+gap//2,y0+r*t+gap//2),m)
# lifted tile
r,cc=lift
tile=panel.crop((cc*t+gap//2,r*t+gap//2,(cc+1)*t-gap//2,(r+1)*t-gap//2))
m=Image.new('L',tile.size,0); ImageDraw.Draw(m).rounded_rectangle([0,0,tile.size[0]-1,tile.size[1]-1],radius=26,fill=255)
hi,shd=bevel(m,12); tile.paste((255,240,215),(0,0),hi); tile.paste((0,0,0),(0,0),shd)
rgba=tile.convert('RGBA'); rgba.putalpha(m)
sc=1.12; rgba=rgba.resize((int(rgba.size[0]*sc),int(rgba.size[1]*sc)),Image.LANCZOS).rotate(-14,resample=Image.BICUBIC,expand=True)
px=int(sx+ (t-gap)/2 - rgba.size[0]/2 + 70); py=int(sy+(t-gap)/2-rgba.size[1]/2+40)
a=rgba.getchannel('A')
shl=Image.new('L',(S,S),0); shl.paste(a,(px+30,py+70)); shl=shl.filter(ImageFilter.GaussianBlur(45)).point(lambda v:int(v*0.75))
canvas.paste((0,0,0,255),(0,0),shl)
canvas.alpha_composite(rgba,(px,py))
out=vignette(canvas,0.45); out=gloss(out,22)
save(out,'C.png')
