# 頭の写真を UV に焼いて、向きの重みで混ぜる
import numpy as np, cv2, view, ras, carve, back, skin
g=np.load('gh.npz'); T=g['T']; TT=g['TT']; TU=g['TU']; VN=list(g['VN'])
def uv(R):
    m=np.where(TT==1001)[0]; U=TU[m].copy(); U-=np.floor(U.reshape(-1,2).min(0)); P=np.stack([U[...,0]*R,(1-U[...,1])*R],-1); i,b,_=ras.raster(P,np.zeros(P.shape[:2]),R,R); return m,i,b
def one(vw,im,X,m,i,b,k0=.12,tol=.003,per=None):  # X: この写真のときの形（髪のふくらみ込み）
    H,W=im.shape[:2]; q=max(1,1536//W); p,z=vw.px(X,q); zb=ras.raster(p[T],z[T],W*q,H*q)[2]; N=ras.vnormals(X,T); V=T[m]
    Px=ras.interp(i,b,X[V]); n=ras.interp(i,b,N[V]); n/=np.maximum(np.linalg.norm(n,axis=-1,keepdims=True),1e-9); P,Z=vw.px(Px); c=(n*vw.dirs(Px)).sum(-1); P=P.astype(np.float32)
    # 縁で背景を拾わないように、奥行きの崖の近くは使わない
    e=zb.copy(); e[e>1e8]=9; near=cv2.erode(e,np.ones((5,5))); edge=(e-near>.012).astype(np.uint8); edge=cv2.dilate(edge,np.ones((2*q+1,2*q+1)))
    zz=cv2.remap(e,P[...,0]*q-.5,P[...,1]*q-.5,cv2.INTER_NEAREST,borderValue=-1); ed=cv2.remap(edge,P[...,0]*q-.5,P[...,1]*q-.5,cv2.INTER_NEAREST)
    w=np.clip((c-k0)/(1-k0),0,1)*(Z<=zz+tol)*(i>=0)*(ed==0)*((P>3)&(P<np.array([W-4,H-4]))).all(-1)
    if per is not None:
        r=max(3,W//130)|1; pe=cv2.GaussianBlur(cv2.erode(per.astype(np.uint8),np.ones((r,r))).astype(np.float32),(0,0),W/500.); w=w*np.clip(cv2.remap(pe,P[...,0]-.5,P[...,1]-.5,cv2.INTER_LINEAR)*2-1,0,1)
    return cv2.remap(im.astype(np.float32),P[...,0]-.5,P[...,1]-.5,cv2.INTER_LANCZOS4,borderMode=cv2.BORDER_REPLICATE).clip(0,255),w.astype(np.float32)
def pyr(x,n):
    o=[x]
    for _ in range(n): o.append(cv2.pyrDown(o[-1]))
    return o
def mband(cs,ws,n=6):
    W=np.stack(ws); tot=W.sum(0); W=W/np.maximum(tot,1e-6); out=None; nn=None
    for c,w in zip(cs,W):
        c=fill(c,w>1e-3); gp=pyr(c.astype(np.float32),n); wp=pyr(w.astype(np.float32),n); L=[gp[k]-cv2.pyrUp(gp[k+1],dstsize=gp[k].shape[1::-1]) for k in range(n)]+[gp[n]]; L=[l*x[...,None] for l,x in zip(L,wp)]
        out=L if out is None else [a+b for a,b in zip(out,L)]; nn=wp if nn is None else [a+b for a,b in zip(nn,wp)]
    out=[o/np.maximum(x,1e-3)[...,None] for o,x in zip(out,nn)]; r=out[-1]
    for k in range(n-1,-1,-1): r=cv2.pyrUp(r,dstsize=out[k].shape[1::-1])+out[k]
    return r
def fill(c,w,n=9):  # 色の無い所をまわりから
    w=(w>0).astype(np.float32); A=[c*w[...,None]]; B=[w]
    for _ in range(n): A.append(cv2.pyrDown(A[-1])); B.append(cv2.pyrDown(B[-1]))
    r=A[-1]/np.maximum(B[-1],1e-6)[...,None]
    for k in range(n-1,-1,-1):
        u=cv2.pyrUp(r,dstsize=A[k].shape[1::-1]); b=np.clip(B[k],0,1)[...,None]; r=np.where(b>1e-4,A[k]/np.maximum(b,1e-4)*b+u*(1-b),u)
    return r
