from v2 import *
def kilim_panel(w,h):
    c=Image.new('RGB',(S,S),(186,46,42))
    cx,cy=S//2,S//2; st=64; R2=(198,54,48)
    for r,col in [(832,IND),(704,GOLD),(576,R2),(448,CREAM),(320,IND),(192,GOLD),(64,CREAM)]:
        paint(c, stepped_diamond(cx,cy,r,st), col, 9)
    for dx,dy in [(0,-512),(0,512),(-512,0),(512,0)]:
        paint(c, stepped_diamond(cx+dx,cy+dy,64,32), CREAM, 5)
    for (x,y) in [(0,0),(S,0),(0,S),(S,S)]:
        for r,col in [(576,IND),(448,GOLD),(320,CREAM),(192,IND),(64,GOLD)]:
            paint(c, stepped_diamond(x,y,r,st), col, 9)
    c=tex_overlay(c,0.9)
    return c.resize((w,h),Image.LANCZOS)
