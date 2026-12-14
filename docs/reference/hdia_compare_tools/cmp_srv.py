import glob,os,sys
base=sys.argv[1] if len(sys.argv)>1 else 'out_srv'
def srv(p):
    for l in open(p,encoding='utf-8'):
        if l.startswith('SERVER\t'): return l.rstrip('\n').split('\t')[1:]
    return None
same=diff=0; rows=[]
for hp in sorted(glob.glob(base+'/OP*/*/hdia/hdia_dump.tsv')):
    kp=os.path.join(os.path.dirname(os.path.dirname(hp)),'kalign','kalign_dump.tsv')
    a,b=srv(hp),srv(kp)
    case=hp.split(os.sep)[1]+' '+hp.split(os.sep)[2]
    if a==b and a: same+=1
    else: diff+=1; rows.append((case,a,b))
print('서버 전송 값 HDIA=K-align:',same,'/',same+diff,' 다름',diff)
for r in rows[:12]: print(r)
