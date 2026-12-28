# 目印から、同じ人の頭を何枚かの写真に同時に合わせる（ガウス・ニュートン）
import numpy as np, sys, cv2
from scipy.spatial.transform import Rotation as Ro
g=np.load('gh.npz'); V0=g['V'].astype(float); IB=g['IB'].astype(float)
def fit(lms,whs,f35=85.,sid=1.,sex=.6,px=1.2,it=25,EB=None,idx=None,verbose=True):
    # lms [(点(729,2),重み)]、whs [(W,H)]。px：W=768 のときの目印のばらつき
    J=g['J'][1]; b=V0[idx]; I=IB[:,idx]; E=EB[:,idx].astype(float); hw=g['SW'][1][idx]; nI,nE=len(I),len(E); F=len(lms)
    be=np.zeros(nI); ex=[np.zeros(nE) for _ in lms]; P=[]
    for (l,w),(W,H) in zip(lms,whs):
        f=f35/36*W; R=np.diag([1.,-1,-1]); s=np.linalg.norm(l.max(0)-l.min(0))/np.linalg.norm(np.ptp(b[:,:2],axis=0)); c=np.average(l,axis=0,weights=w+1e-6)
        # はじめの向き：何通りか試す
        best=None
        for yaw in np.radians([0,-45,45,-80,80]):
            Rk=R@Ro.from_rotvec([0,yaw,0]).as_matrix(); z=f/s; t=np.array([(c[0]-W/2)/f*z,(c[1]-H/2)/f*z,z])-Rk@b.mean(0); q=[Rk,t]
            for _ in range(12): q,e=pose(q,b,l,w*hw,f,W,H)
            if best is None or e<best[0]: best=(e,q)
        P.append([*best[1],f]); 
        if verbose: print('はじめの誤差',round(best[0],2),'px')
    for k in range(it):
        n=nI+F*(nE+6); A=np.zeros((n,n)); y=np.zeros(n); A[range(nI),range(nI)]+=1/sid**2; y[:nI]-=be/sid**2; er=[]
        for v in range(F):
            (l,w),(W,H)=lms[v],whs[v]; R,t,f=P[v]; X=b+np.tensordot(be,I,1)+np.tensordot(ex[v],E,1); Y=X@R.T+t; p=f*Y[:,:2]/Y[:,2:]+[W/2,H/2]; r=l-p
            sg=px*W/768; e=np.linalg.norm(r,axis=1); ww=np.sqrt(w*hw/(1+(e/(3*sg))**2))/sg; er.append(np.average(e,weights=w*hw+1e-9))
            Jp=np.zeros((len(p),2,3)); Jp[:,0,0]=f/Y[:,2]; Jp[:,1,1]=f/Y[:,2]; Jp[:,:,2]=-(p-[W/2,H/2])/Y[:,2:]
            JR=Jp@R; ji=np.einsum('nij,knj->nik',JR,I); je=np.einsum('nij,knj->nik',JR,E); Z=Y-t; sk=np.zeros((len(p),3,3)); sk[:,0,1]=Z[:,2]; sk[:,0,2]=-Z[:,1]; sk[:,1,0]=-Z[:,2]; sk[:,1,2]=Z[:,0]; sk[:,2,0]=Z[:,1]; sk[:,2,1]=-Z[:,0]
            jr=Jp@sk; M=np.concatenate([ji,je,jr,Jp],2)*ww[:,None,None]; M=M.reshape(-1,M.shape[2]); rr=(r*ww[:,None]).ravel()
            o=nI+v*(nE+6); ix=np.concatenate([np.arange(nI),np.arange(o,o+nE+6)]); A[np.ix_(ix,ix)]+=M.T@M; y[ix]+=M.T@rr; q=np.arange(o,o+nE); A[q,q]+=1/sex**2; y[q]-=ex[v]/sex**2
        d=np.linalg.solve(A+1e-6*np.eye(n),y); be+=d[:nI]
        for v in range(F):
            o=nI+v*(nE+6); ex[v]+=d[o:o+nE]; P[v][0]=Ro.from_rotvec(d[o+nE:o+nE+3]).as_matrix()@P[v][0]; P[v][1]=P[v][1]+d[o+nE+3:o+nE+6]
    if verbose: print('誤差 px',np.round(er,2),'id',np.abs(be).max().round(2),np.linalg.norm(be).round(2),'ex',[np.linalg.norm(x).round(2) for x in ex])
    return be,ex,P
def pose(q,b,l,w,f,W,H):
    R,t=q; Z=b@R.T; Y=Z+t; p=f*Y[:,:2]/Y[:,2:]+[W/2,H/2]; r=l-p; e=np.linalg.norm(r,axis=1); s=max(3.,np.median(e)*2); ww=np.sqrt(w/(1+(e/s)**2)); Jp=np.zeros((len(p),2,3)); Jp[:,0,0]=f/Y[:,2]; Jp[:,1,1]=f/Y[:,2]; Jp[:,:,2]=-(p-[W/2,H/2])/Y[:,2:]
    sk=np.zeros((len(p),3,3)); sk[:,0,1]=Z[:,2]; sk[:,0,2]=-Z[:,1]; sk[:,1,0]=-Z[:,2]; sk[:,1,2]=Z[:,0]; sk[:,2,0]=Z[:,1]; sk[:,2,1]=-Z[:,0]
    M=(np.concatenate([Jp@sk,Jp],2)*ww[:,None,None]).reshape(-1,6); d=np.linalg.solve(M.T@M+1e-6*np.eye(6),M.T@(r*ww[:,None]).ravel()); return [Ro.from_rotvec(d[:3]).as_matrix()@R,t+d[3:]],np.average(e,weights=w+1e-9)
if __name__=='__main__':
    lm=np.load(sys.argv[1]); out=sys.argv[2]; ims=[cv2.imread(x) for x in sys.argv[3:]]; EB=lm['EB']; idx=lm['idx']
    be,ex,P=fit([(lm[f'l{k}'].astype(float),lm[f'w{k}'].astype(float)/lm['w0'].mean()) for k in range(len(ims))],[(i.shape[1],i.shape[0]) for i in ims],EB=EB,idx=idx)
    o=dict(id=be,neutral=V0+np.tensordot(be,IB,1),K=np.array([p[2] for p in P]))
    for k,(R,t,f) in enumerate(P):
        X=o['neutral']+np.tensordot(ex[k],EB,1); v=X@R.T+t; o.update({f'expr{k}':X,f'v{k}':v,f'p{k}':f*v[:,:2]/v[:,2:]+[ims[k].shape[1]/2,ims[k].shape[0]/2],f'wh{k}':np.array([ims[k].shape[1],ims[k].shape[0]]),f'R{k}':R,f't{k}':t})
        print('向き',Ro.from_matrix(np.diag([1,-1,-1])@R).as_euler('yxz',degrees=True).round(1),t.round(3))
    np.savez(out,**o)
