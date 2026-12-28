# 写真の光（片側からの影・てかり）を、面の向きから見積もって弱める
import numpy as np, cv2, ras
def s2l(x): x=np.clip(x/255.,0,1); return np.where(x<=.04045,x/12.92,((x+.055)/1.055)**2.4)
def l2s(x): x=np.clip(x,0,1); return 255*np.where(x<=.0031308,x*12.92,1.055*x**(1/2.4)-.055)
def sh(n):
    x,y,z=n[...,0],n[...,1],n[...,2]; return np.stack([np.ones_like(x),x,y,z,x*y,x*z,y*z,x*x-y*y,3*z*z-1],-1)
def skinmask(bgr):
    y=cv2.cvtColor(np.clip(bgr,0,255).astype(np.uint8),cv2.COLOR_BGR2YCrCb).astype(np.float32); cr,cb=y[...,1],y[...,2]
    return (cr>136)&(cr<178)&(cb>85)&(cb<127)&(y[...,0]>70)
def delight(bgr,n,w,keep=.25,it=6):
    # bgr 0-255、n 面の向き（頭の座標）、w 使う重み
    L=s2l(bgr); m=skinmask(bgr)&(w>.25); B=sh(n[m]); Y=np.log(np.maximum(L[m],1e-3)); W=w[m][:,None]; 
    sel=np.random.default_rng(0).choice(len(B),min(len(B),120000),replace=False); B=B[sel]; Y=Y[sel]; W=W[sel]; r=np.ones((len(B),1))
    for _ in range(it):
        A=B*W*r; C=np.linalg.solve(A.T@B+1e-1*np.eye(9),A.T@Y); e=np.abs(Y-B@C).mean(1,keepdims=True); r=1/(1+(e/.12)**2)
    S=sh(n)@C; ref=np.median(B@C,0); D=np.clip(S-ref,-1.1,.7)*(1-keep); return l2s(L*np.exp(-D)),C
