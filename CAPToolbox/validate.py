import math

# 尺寸分段边界 mm
B=[0,3,6,10,18,30,50,80,120,180,250,315,400,500,630,800,1000,1250,1600,2000,2500,3150]
def seg(d):
    for i in range(len(B)-1):
        if B[i] < d <= B[i+1] or (i==0 and d<=B[1]):
            return i
    return len(B)-2
def Dgeo(s):
    if s==0: return 1.0
    return math.sqrt(B[s]*B[s+1])
def iunit(d):
    if d<=3: return 0.54
    D=Dgeo(seg(d))
    return 0.45*D**(1/3)+0.001*D
def r2(x):
    if x==0: return 0
    import math as m
    n=m.floor(m.log10(abs(x)))-1
    f=10**n
    return round(x/f)*f
def IT(d,g):
    # g: 1..18 ; special 01->0.1? handle grade 01 as 0
    D=Dgeo(seg(d))
    if g==1:  # IT01
        return r2(0.3+0.008*D)
    if g==0:  # IT0
        return r2(0.5+0.012*D)
    if g==1:
        pass
    # map: use grade number 1..18 where IT1..IT18
    if g<=4:
        IT1=r2(0.8+0.020*D)
        IT5=7*iunit(d)
        if g==1: return IT1
        if g==2: return r2(IT1*(IT5/IT1)**0.25)
        if g==3: return r2(IT1*(IT5/IT1)**0.5)
        if g==4: return r2(IT1*(IT5/IT1)**0.75)
    fac={5:7,6:10,7:16,8:25,9:40,10:64,11:100,12:160,13:250,14:400,15:640,16:1000,17:1600,18:2500}
    return r2(fac[g]*iunit(d))

# 校验锚点 (d, grade, expected um)
anchors=[(100,6,22),(100,7,35),(100,8,54),(100,9,87),(100,10,140),(100,11,220),(100,12,350),(100,13,540),(100,14,870),
         (50,6,16),(50,7,25),(50,11,160),(20,6,13),(20,7,21),(10,6,9),(3,6,6),(30,6,16),(80,6,22),(120,6,25)]
print("== IT anchors ==")
for d,g,e in anchors:
    got=IT(d,g)
    print(f"d={d:>4} IT{g:<2} got={got:>6} exp={e:>6} {'OK' if abs(got-e)<=max(2,e*0.03) else 'XX'}")

# 基本偏差 (轴) 公式
def es_shaft(letter,d):
    s=seg(d); D=Dgeo(s)
    if letter=='a': return -(265+1.3*D) if d<=120 else -3.5*D
    if letter=='b': return -(140+0.85*D) if d<=160 else -1.8*D
    if letter=='c': return -52*D**0.2 if d<=40 else -(95+0.8*D)
    if letter=='d': return -16*D**0.44
    if letter=='e': return -11*D**0.41
    if letter=='f': return -5.5*D**0.41
    if letter=='g': return -2.5*D**0.34
    if letter=='h': return 0
    return None
def ei_shaft(letter,d,it7,it6,it8):
    s=seg(d); D=Dgeo(s)
    if letter=='k': return 0.6*D**(1/3) if d<=500 else 0
    if letter=='m': return (it7-it6) if d<=500 else 0.024*D+12.6
    if letter=='n': return 5*D**0.34 if d<=500 else 0.04*D+21
    if letter=='p':
        # IT7 + 0~5 分段增量
        inc=[0,0,0,1,1,1,2,2,3,4,4,5,5]
        return it7+inc[min(s,12)] if d<=500 else 0.072*D+37.8
    if letter=='s':
        if d<=50:
            inc=[1,2,2,3,3,4][min(s,5)]
            return it8+inc
        return it7+0.4*D
    if letter=='t': return it7+0.63*D
    if letter=='u': return it7+D
    if letter=='v': return it7+1.25*D
    if letter=='x': return it7+1.6*D
    if letter=='y': return it7+2*D
    if letter=='z': return it7+2.5*D
    if letter=='za': return it7+3.15*D
    if letter=='zb': return it7+4*D
    if letter=='zc': return it7+5*D
    return None

print("== shaft deviations at d=100 (80-120) ==")
it6=IT(100,6); it7=IT(100,7); it8=IT(100,8)
for L in ['a','b','c','d','e','f','g','h']:
    print(f"{L}: es={es_shaft(L,100):.1f}")
for L in ['k','m','n','p','r','s','t','u','v','x','z']:
    if L=='r':
        p=ei_shaft('p',100,it7,it6,it8); s=ei_shaft('s',100,it7,it6,it8)
        r=math.sqrt(p*s); print(f"r: ei={r:.1f}")
    else:
        print(f"{L}: ei={ei_shaft(L,100,it7,it6,it8):.1f}")

# 锚点: 100 h6 0/-22 ; f6 -36/-58 ; g6 -12/-34 ; k6 +3/+25 ; m6 +13/+35 ; n6 +23/+45 ; p6 +37/+59
print("== band check d=100 ==")
def band(letter,grade,d):
    it=IT(d,grade)
    if letter in 'abcdefgh':
        es=round(es_shaft(letter,d)); ei=es-it
    elif letter=='js':
        es=it/2; ei=-it/2
    else:
        ei=round(ei_shaft(letter,d,IT(d,7),IT(d,6),IT(d,8))); es=ei+it
    return es,ei
for L,g in [('h',6),('f',6),('g',6),('k',6),('m',6),('n',6),('p',6),('s',6),('u',6)]:
    es,ei=band(L,g,100)
    print(f"100 {L}{g}: es={es:+d} ei={ei:+d}")
