from PIL import Image, ImageDraw, ImageFilter, ImageChops, ImageOps
import random, math
S=2048
def weave_tex(size=S, rows=96, seed=5):
    """fine tileable weft texture (L, ~128 mean)"""
    random.seed(seed)
    im=Image.new('L',(size,size),110); d=ImageDraw.Draw(im)
    ch=size/rows; cw=ch*1.9
    for r in range(rows):
        off=cw/2 if r%2 else 0
        x=-cw+off
        while x<size+cw:
            v=150+random.randint(-18,18)
            d.rounded_rectangle([x+1.5,r*ch+1.5,x+cw-1.5,r*ch+ch-1.5],radius=ch*0.48,fill=v)
            x+=cw
    im=im.filter(ImageFilter.GaussianBlur(1.6))
    n=Image.effect_noise((size,size),40).filter(ImageFilter.GaussianBlur(0.8))
    return Image.blend(im,n,0.10)
TEX=None
def tex():
    global TEX
    if TEX is None: TEX=weave_tex()
    return TEX
def apply_tex(rgb, amount=0.22):
    t=tex().point(lambda v: int(128+(v-128)*amount*4))
    t=t.convert('RGB')
    # overlay-ish: multiply by t/128
    return ImageChops.multiply(rgb, t.point(lambda v:min(255,int(v*1.0)))).point(lambda v:min(255,int(v*255/128*0.5+v*0.5*0+0))) if False else Image.blend(rgb, ImageChops.multiply(rgb,ImageChops.add(t,t)) if False else ImageChops.overlay(rgb,t), 1.0)
def bevel(mask, depth=10, light=0.35, dark=0.35):
    """returns (highlight L, shadow L) for a shape mask"""
    b=mask.filter(ImageFilter.GaussianBlur(depth))
    hi=ImageChops.subtract(b, ImageChops.offset(b,depth//2,depth//2))
    sh=ImageChops.subtract(b, ImageChops.offset(b,-depth//2,-depth//2))
    hi=ImageChops.multiply(hi.point(lambda v:min(255,v*4)),mask).point(lambda v:int(v*light))
    sh=ImageChops.multiply(sh.point(lambda v:min(255,v*4)),mask).point(lambda v:int(v*dark))
    return hi,sh
def paint(canvas, mask, color, bev=10, shadow=None):
    if shadow:
        off,blur,a=shadow
        m=ImageChops.offset(mask,*off).filter(ImageFilter.GaussianBlur(blur)).point(lambda v:int(v*a/255))
        canvas.paste((10,4,6),(0,0),m)
    canvas.paste(color,(0,0),mask)
    if bev:
        hi,sh=bevel(mask,bev)
        canvas.paste((255,240,215),(0,0),hi); canvas.paste((0,0,0),(0,0),sh)
def stepped_diamond(cx,cy,r,step,size=S):
    """stepped (kilim-style) diamond mask, radius r, stair step px"""
    m=Image.new('L',(size,size),0); d=ImageDraw.Draw(m)
    n=int(r//step)
    for i in range(-n,n+1):
        w=(n-abs(i))*step
        d.rectangle([cx-w-step/2,cy+i*step-step/2,cx+w+step/2,cy+i*step+step/2],fill=255)
    return m
def ring(cx,cy,r_out,r_in,step):
    return ImageChops.subtract(stepped_diamond(cx,cy,r_out,step),stepped_diamond(cx,cy,r_in,step))
def radial_bg(c_in,c_out,center=(0.5,0.45),size=S,k=1.1):
    g=Image.radial_gradient('L').resize((size*2,size*2))
    cx,cy=int(size*center[0]),int(size*center[1])
    g=g.crop((size-cx,size-cy,2*size-cx,2*size-cy)).point(lambda v:min(255,int(v*k)))
    return Image.composite(Image.new('RGB',(size,size),c_out),Image.new('RGB',(size,size),c_in),g)
def sawtooth_border(size=S, inset=110, tooth=48, width=40):
    m=Image.new('L',(size,size),0); d=ImageDraw.Draw(m)
    a,b=inset,size-inset
    d.rectangle([a,a,b,b],outline=255,width=width)
    # triangles inward
    n=int((b-a)//tooth)
    for i in range(n):
        x=a+i*tooth+tooth/2
        for (p) in [ [(x-tooth/2,a+width),(x+tooth/2,a+width),(x,a+width+tooth*0.6)],
                     [(x-tooth/2,b-width),(x+tooth/2,b-width),(x,b-width-tooth*0.6)],
                     [(a+width,x-tooth/2),(a+width,x+tooth/2),(a+width+tooth*0.6,x)],
                     [(b-width,x-tooth/2),(b-width,x+tooth/2),(b-width-tooth*0.6,x)] ]:
            d.polygon(p,fill=255)
    return m
def save(img,name):
    img=img.convert('RGB').resize((1024,1024),Image.LANCZOS); img.save(name); return img
RED=(176,42,40); DRED=(96,18,22); IND=(28,40,80); GOLD=(232,170,62); CREAM=(246,234,208); TEAL=(30,118,112)
def tex_overlay(rgb, amount=1.0):
    t=tex().point(lambda v: max(0,min(255,int(128+(v-128)*amount))))
    return ImageChops.overlay(rgb, t.convert('RGB'))
def vignette(img, k=0.55, center=(0.5,0.45)):
    g=Image.radial_gradient('L').resize((S*2,S*2))
    cx,cy=int(S*center[0]),int(S*center[1])
    g=g.crop((S-cx,S-cy,2*S-cx,2*S-cy)).point(lambda v:int(255*min(1,(v/255)**1.8*k)))
    return Image.composite(Image.new('RGB',(S,S),(0,0,0)),img.convert('RGB'),g)
def gloss(img, a=40):
    """soft top light"""
    g=Image.linear_gradient('L').resize((S,S)).point(lambda v:int((255-v)*a/255))
    return Image.composite(Image.new('RGB',(S,S),(255,236,210)),img,g)
