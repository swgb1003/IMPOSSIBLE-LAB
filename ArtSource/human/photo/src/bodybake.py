# 体の写真（平行投影）を服・靴・手の UV に貼る
import numpy as np, cv2, json, ras
P=np.load('bv/pose.npz'); META=json.load(open('bv/meta.json')); NAMES=sorted({k.split('/')[0] for k in P.files})
def cam(name):
    m=META[name]; d=np.array(m['d'],float); r=np.cross([0,0,1.],d); r/=np.linalg.norm(r); return d,r,np.array(m['c'],float),m['s']
def px(X,name,W):  # 画素と奥行き（小さいほど手前）
    d,r,c,s=cam(name); Y=X-c; return np.stack([(Y@r/s+.5)*W,(.5-Y[...,2]/s)*W],-1),-(Y@d)
def zbuf(name,W):
    t=[];z=[]
    for n in NAMES:
        p,q=px(P[n+'/v'],name,W); T=P[n+'/t']; t.append(p[T]); z.append(q[T])
    return ras.raster(np.concatenate(t),np.concatenate(z),W,W)[2]
def uvr(n,R):
    U=P[n+'/uv']; U=np.stack([U[...,0]*R,(1-U[...,1])*R],-1); return ras.raster(U,np.zeros(U.shape[:2]),R,R)[:2]
def bake(n,imgs,R,ib=None,k0=.1,tol=.006):  # imgs {名前: BGR} → [(色,重み)]
    i,b=uvr(n,R) if ib is None else ib; V=P[n+'/v']; T=P[n+'/t']; N=ras.vnormals(V,T); X=ras.interp(i,b,V[T]); Nn=ras.interp(i,b,N[T]); Nn/=np.maximum(np.linalg.norm(Nn,axis=-1,keepdims=True),1e-9); out=[]
    for name,im in imgs.items():
        W=im.shape[0]; d,r,c,s=cam(name); q,z=px(X,name,W); zb=zbuf(name,1024); k=1024/W
        zz=cv2.remap(zb,(q[...,0]*k-.5).astype(np.float32),(q[...,1]*k-.5).astype(np.float32),cv2.INTER_NEAREST,borderValue=-9.)
        c_=(Nn@d); ins=(q>3).all(-1)&(q<W-4).all(-1); w=np.clip((c_-k0)/(1-k0),0,1)*(z<=zz+tol)*ins*(i>=0)
        out.append((cv2.remap(im.astype(np.float32),(q[...,0]-.5).astype(np.float32),(q[...,1]-.5).astype(np.float32),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE),w.astype(np.float32)))
    return i,b,out
if __name__=='__main__':
    print(NAMES); i,b,o=bake('male_casualsuit01',{k:cv2.imread(f'bv/r_{k}.png') for k in META},1024)
    W=np.stack([w for _,w in o])**3; C=np.stack([c for c,_ in o]); s=W.sum(0); I=(C*W[...,None]).sum(0)/np.maximum(s,1e-6)[...,None]; I[s<1e-6]=(0,0,255); I[i<0]=0; cv2.imwrite('bb.png',I); print('覆えた割合',(s>1e-6)[i>=0].mean())
