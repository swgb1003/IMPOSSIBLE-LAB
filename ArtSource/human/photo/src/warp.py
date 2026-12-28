# 写真を、体の形の輪郭（全体・シャツ・ズボン・靴・肌）にぴったり合うように曲げる
import numpy as np, cv2, json, ras, sys
import bodybake as bb
P=bb.P
def model_labels(name,W):  # 0 背景 1 シャツ 2 ズボン・ベルト 3 靴 4 肌 5 髪
    t=[];z=[];l=[]
    for n in bb.NAMES:
        p,q=bb.px(P[n+'/v'],name,W); T=P[n+'/t']; t.append(p[T]); z.append(q[T])
        if n=='male_casualsuit01': u=P[n+'/uv'].mean(1); a=np.where((u[:,0]>.34)&(u[:,0]<.72),2,1)
        elif 'shoes' in n: a=np.full(len(T),3)
        elif n=='short04': a=np.full(len(T),5)
        else: a=np.full(len(T),4)
        l.append(a)
    i=ras.raster(np.concatenate(t),np.concatenate(z),W,W)[0]; L=np.concatenate(l); return np.where(i>=0,L[i],0).astype(np.uint8)
def person(im):
    H,W=im.shape[:2]; b=im.astype(np.float32); bg=np.stack([np.interp(np.arange(W),[0,W-1],[np.median(b[y,:12,c]),np.median(b[y,-12:,c])]) for y in range(H) for c in range(3)]).reshape(H,3,W).transpose(0,2,1) if False else None
    m=np.full((H,W),cv2.GC_PR_BGD,np.uint8); lum=b.mean(-1); sat=b.max(-1)-b.min(-1); m[(lum<120)|(sat>70)]=cv2.GC_PR_FGD; m[(lum<70)]=cv2.GC_FGD; m[(lum>200)&(sat<22)]=cv2.GC_PR_BGD; m[:6]=cv2.GC_BGD
    a,c=np.zeros((1,65)),np.zeros((1,65)); cv2.grabCut(im,m,None,a,c,5,cv2.GC_INIT_WITH_MASK); r=((m==1)|(m==3)).astype(np.uint8); r=cv2.morphologyEx(r,cv2.MORPH_OPEN,np.ones((5,5))); n,l,s,_=cv2.connectedComponentsWithStats(r); k=np.zeros_like(r)
    for j in range(1,n):
        if s[j,4]>H*W*.004: k[l==j]=1
    return k
def sdf(m): m=m.astype(np.uint8); return cv2.distanceTransform(m,cv2.DIST_L2,5)-cv2.distanceTransform(1-m,cv2.DIST_L2,5)
def register(pairs,W0,clip=12,sig=(22,14,9,6,4),it=22,init=None):  # pairs [(写真の範囲, 形の範囲, 重み)]
    W=256; pairs=[(cv2.resize(a.astype(np.float32),(W,W),interpolation=cv2.INTER_AREA)>.5,cv2.resize(b.astype(np.float32),(W,W),interpolation=cv2.INTER_AREA)>.5,w) for a,b,w in pairs]
    yy,xx=np.mgrid[0:W,0:W].astype(np.float32); u=np.zeros((W,W,2),np.float32) if init is None else init.copy()
    Q=[(sdf(a),sdf(b),w) for a,b,w in pairs if a.sum()>200 and b.sum()>200]
    for s in sig:
        for _ in range(it):
            num=np.zeros_like(u); den=np.full((W,W),1e-3,np.float32)
            for a,b,w in Q:
                A=cv2.remap(a,xx+u[...,0],yy+u[...,1],cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE); gx=cv2.Sobel(A,cv2.CV_32F,1,0,scale=.125); gy=cv2.Sobel(A,cv2.CV_32F,0,1,scale=.125); d=np.clip(A,-clip,clip)-np.clip(b,-clip,clip); k=w*np.exp(-(b/4)**2)
                num[...,0]+=k*d*gx; num[...,1]+=k*d*gy; den+=k*(gx*gx+gy*gy)*.5
            du=cv2.GaussianBlur(num,(0,0),s)/ (cv2.GaussianBlur(den,(0,0),s)[...,None]+2e-3); n=np.linalg.norm(du,axis=-1,keepdims=True); u-=du*np.minimum(1,1.5/np.maximum(n,1e-6))*.7
        u=cv2.GaussianBlur(u,(0,0),s*.3)
    return u
def apply(im,u):
    W=im.shape[1]; k=W/u.shape[0]; U=cv2.resize(u,(W,W),interpolation=cv2.INTER_CUBIC)*k; yy,xx=np.mgrid[0:W,0:W].astype(np.float32); return cv2.remap(im,xx+U[...,0],yy+U[...,1],cv2.INTER_CUBIC,borderMode=cv2.BORDER_REFLECT)
def photo_labels(im,p):  # シャツ（青）・靴（白）・肌・それ以外（ベルトとズボン）
    b=im.astype(np.float32); hsv=cv2.cvtColor(im,cv2.COLOR_BGR2YCrCb); skin=p.astype(bool)&(hsv[...,1]>142)&(hsv[...,0]>70); return skin
def cloth(im):  # 青い布と黒いベルト（肌・髪・背景を除く）
    b=im.astype(np.float32); B,G_,R_=b[...,0],b[...,1],b[...,2]; m=((B-R_>14)&(b.mean(-1)<150))|((b.max(-1)<62)&(R_-B<8)); return cv2.morphologyEx(m.astype(np.uint8),cv2.MORPH_CLOSE,np.ones((5,5)))
def big(m,k=1,mn=400):
    n,l,s,_=cv2.connectedComponentsWithStats(m.astype(np.uint8)); o=sorted(range(1,n),key=lambda j:-s[j,4])[:k]; r=np.zeros(m.shape,np.uint8)
    for j in o:
        if s[j,4]>mn: r[l==j]=1
    return cv2.morphologyEx(r,cv2.MORPH_CLOSE,np.ones((9,9)))
def hem(im,y0,y1):  # ベルトの上の端（列ごと）
    W=im.shape[1]; b=im.astype(np.float32); d=(b.max(-1)<58)&(b.max(-1)-b.min(-1)<26); d=cv2.morphologyEx(d.astype(np.uint8),cv2.MORPH_OPEN,np.ones((9,5))); y=np.full(W,np.nan)
    for x in range(W):
        q=np.where(d[y0:y1,x])[0]
        if len(q): y[x]=y0+q[0]
    x=np.arange(W); ok=~np.isnan(y)&(np.abs(x-W/2)<W*.19); c=None
    for _ in range(4): c=np.polyfit(x[ok],y[ok],2); e=np.abs(np.polyval(c,x)-y); ok=ok&(np.nan_to_num(e,nan=99)<max(4,np.median(e[ok])*2.5))
    return np.polyval(c,x)
if __name__=='__main__':
    name,img,out=sys.argv[1:4]; im=cv2.imread(img); W=im.shape[0]; L=model_labels(name,W); c=cloth(im); part=name.split('_')[1]; k=768/W; pairs=[]
    neck=int(float(sys.argv[4])*W) if len(sys.argv)>4 else 0
    c[:neck]=0; c=big(c,1 if part=='up' else 2); ml=((L==1)|(L==2)).astype(np.uint8)
    if part=='up':
        y0,y1=[int(float(v)*W) for v in sys.argv[5].split(',')]; h=hem(im,y0,y1); yy=np.arange(W)[:,None]; lo=(c>0)&(yy>h[None]-1)&(np.abs(np.arange(W)-W/2)<W*.24)[None]; pairs=[(c,ml,1.),(lo,L==2,1.),((c>0)&~lo,L==1,.5)]
    else:
        pairs=[(c,ml,1.)]
        if len(sys.argv)>5:  # 靴：白い所（足もと）
            y0=int(float(sys.argv[5])*W); b=im.astype(np.float32); pr=person(im); sh=(pr>0)&(c==0); sh[:y0]=0; sh=big(sh,2); pairs+=[(sh,L==3,1.),((sh>0)|(c>0),(L==3)|(ml>0),1.)]
    if name=='left_up':
        yy=np.arange(W)[:,None]/W; pairs=[((c>0)&(yy<.813),(L==1)&(yy<.828),1.)]
    u=register(pairs,W); n_=u.shape[0]; e_=np.zeros((n_,n_),np.uint8)
    for j in(0,1,2,3): e_|=cv2.morphologyEx((cv2.resize(L,(n_,n_),interpolation=0)==j).astype(np.uint8),cv2.MORPH_GRADIENT,np.ones((3,3)))
    dd=cv2.distanceTransform(1-e_,cv2.DIST_L2,5); t=np.clip(dd/14,0,1)[...,None]; t=t*t*(3-2*t)
    ww=cv2.GaussianBlur(np.exp(-dd/6).astype(np.float32),(0,0),12)[...,None]+1e-4; us=cv2.GaussianBlur(u*np.exp(-dd/6)[...,None],(0,0),12)/ww; u=u*(1-t)+us*t
    o=apply(im,u); cv2.imwrite(out,o); np.save(out[:-4]+'.npy',u); v=o.copy()
    for j in(1,2,3): v[cv2.morphologyEx((L==j).astype(np.uint8),cv2.MORPH_GRADIENT,np.ones((3,3)))>0]=(0,255,255)
    q=im.copy()
    for (m,_,_),cl in zip(pairs,((0,0,255),(0,255,0),(255,0,255))): q[cv2.morphologyEx(m.astype(np.uint8),cv2.MORPH_GRADIENT,np.ones((3,3)))>0]=cl
    cv2.imwrite(out[:-4]+'_v.jpg',np.hstack([q,v])); print(name,'ずれ 最大',np.abs(u).max().round(1))
