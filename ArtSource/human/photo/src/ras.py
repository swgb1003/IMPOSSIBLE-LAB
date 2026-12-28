# 三角形を画素に塗る（奥行きつき）。返すのは 三角形の番号（無い所 -1）・重心の重み・奥行き
import numpy as np, numba as nb
@nb.njit(cache=True)
def _r(P,Z,W,H):
    idx=np.full((H,W),-1,np.int32); bc=np.zeros((H,W,3),np.float32); zb=np.full((H,W),1e9,np.float32)
    for t in range(P.shape[0]):
        x0,y0=P[t,0]; x1,y1=P[t,1]; x2,y2=P[t,2]
        d=(y1-y2)*(x0-x2)+(x2-x1)*(y0-y2)
        if abs(d)<1e-12 or not np.isfinite(d): continue
        a=max(0,int(np.floor(min(x0,x1,x2)-.5))); b=min(W-1,int(np.ceil(max(x0,x1,x2)))); c=max(0,int(np.floor(min(y0,y1,y2)-.5))); e=min(H-1,int(np.ceil(max(y0,y1,y2))))
        for y in range(c,e+1):
            for x in range(a,b+1):
                px=x+.5; py=y+.5
                u=((y1-y2)*(px-x2)+(x2-x1)*(py-y2))/d; v=((y2-y0)*(px-x2)+(x0-x2)*(py-y2))/d; w=1-u-v
                if u<-1e-5 or v<-1e-5 or w<-1e-5: continue
                z=u*Z[t,0]+v*Z[t,1]+w*Z[t,2]
                if z<zb[y,x]: zb[y,x]=z; idx[y,x]=t; bc[y,x,0]=u; bc[y,x,1]=v; bc[y,x,2]=w
    return idx,bc,zb
def raster(P,Z,W,H): return _r(np.ascontiguousarray(P,dtype=np.float64),np.ascontiguousarray(Z,dtype=np.float64),W,H)
def interp(idx,bc,A):  # A: (三角形,3,k) → (H,W,k)
    m=idx>=0; o=np.zeros(idx.shape+(A.shape[-1],),np.float32); o[m]=np.einsum('nk,nkj->nj',bc[m],A[idx[m]]); return o
def vnormals(V,T):
    n=np.cross(V[T[:,1]]-V[T[:,0]],V[T[:,2]]-V[T[:,0]]); N=np.zeros_like(V); [np.add.at(N,T[:,k],n) for k in range(3)]; return N/np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-20)
