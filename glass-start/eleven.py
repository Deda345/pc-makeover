"""Voice takes and effects from ElevenLabs. Uses the key already stored in Windows. Existing files are never bought twice."""
import os,json,urllib.request,urllib.error,concurrent.futures as cf
def post(p,b,f):
    if os.path.exists(f): return f,'have'
    r=urllib.request.Request('https://api.elevenlabs.io'+p,json.dumps(b).encode(),{'xi-api-key':os.environ['ELEVENLABS_API_KEY'],'Content-Type':'application/json'})
    try:
        x=urllib.request.urlopen(r,timeout=90); d=x.read(); open(f,'wb').write(d); return f,len(d),'credits '+str(x.headers.get('character-cost'))
    except urllib.error.HTTPError as e: return f,e.code,e.read().decode()[:260]
V={'brian':'nPczCjzI2devNBz1zQrb','adam':'eGSd0uV8dNQnZuEEX9lu','bill':'pqHfZKP75CvOlQylNhV4','george':'JBFqnCBsd6RMkjVDRZzb','callum':'N2lVS1w4EtoT3dr4eOWO','commander':'TxWZERZ5Hc6h9dGxVmXa','spuds':'NOpBlnGInO9m6vDvFkFC'}
S={'stability':.5,'similarity_boost':.8,'style':.35,'use_speaker_boost':True}
J=[(f'/v1/text-to-speech/{i}?output_format=mp3_44100_128',{'text':t,'model_id':'eleven_v3','voice_settings':{'stability':.5}},f'voice/el/{n}_{k}.mp3') for n,i in V.items() for k,t in(('a','[deep, slow, epic movie trailer narrator] This is...'),('b','[deep, powerful, epic movie trailer narrator] CUSTOMIZATION.'))]
def fx(n,t,s): return ('/v1/sound-generation?output_format=mp3_44100_128',{'text':t,'duration_seconds':s,'prompt_influence':.55},f'voice/el/fx_{n}.mp3')
J+=[fx('rise','Fast powerful cinematic whoosh rising upward, deep airy movement building quickly, movie trailer transition, no music',1.6),
    fx('land','Single massive cinematic trailer impact, deep sub boom with metallic slam and long dark reverb tail, starts instantly',3),
    fx('hit','Huge epic movie trailer braam horn hit with sub drop and thunderous impact, starts instantly, long tail',4),
    fx('open','Magical cinematic portal opening, big outward energy rush with shimmering sparkling high tail, epic and beautiful, no melody',4)]
J+=[(f'/v1/text-to-speech/{V["spuds"]}?output_format=mp3_44100_128',{'text':t,'model_id':'eleven_v3','voice_settings':{'stability':.5}},f'voice/el/spuds2_{k}.mp3') for k,t in(('a','[warm, slow, telling a grand tale] This is...'),('b','[proud, full of wonder] Customization!'))]
J+=[(f'/v1/text-to-speech/{V["spuds"]}?output_format=mp3_44100_128',{'text':'[deep, powerful, epic movie trailer narrator] '+t,'model_id':'eleven_v3','voice_settings':{'stability':.5}},f'voice/el/spudseye{k}_b.mp3') for k,t in enumerate(('Custom-eye-ZAY-shun.','Custom EYE zation.','Customeyezation.','CUSTOM-EYES-AY-SHUN.'),1)]     # 'eye' in the middle, British style
J+=[(f'/v1/text-to-speech/{V["spuds"]}?output_format=mp3_44100_128',{'text':t,'model_id':'eleven_v3','voice_settings':{'stability':q}},f'voice/el/spudslow{k}_b.mp3') for k,(t,q) in enumerate((('[very low, deep, calm, steady] Customeyezation.',1.0),('[whispering low, deep, grave] Customeyezation.',.5),('[deep, slow, solemn] Customeyezation...',1.0)),1)]
J+=[(f'/v1/text-to-speech/{V["spuds"]}?output_format=mp3_44100_128',{'text':t,'model_id':'eleven_v3','voice_settings':{'stability':q}},f'voice/el/{n}.mp3') for n,t,q in (
    ('welcome1','[deep, slow, epic movie trailer narrator] Welcome...',.5),('welcome2','[very low, deep, calm, steady] Welcome.',1.0),('welcome3','[deep, slow, solemn] Welcome...',1.0),
    ('dexter1','[deep, powerful, epic movie trailer narrator] Dexter.',.5),('dexter2','[very low, deep, calm, steady] Dexter.',1.0),('dexter3','[deep, slow, solemn] Dexter...',1.0))]
J+=[fx('fly1','Soft deep airy whoosh of something flying past fast, pure rushing wind, smooth swell and fade, cinematic, no tone, no buzz, no hum, no engine, no music',2.2),
    fx('fly2','Smooth cinematic air whoosh, long soft wind swoosh passing from one side to the other, natural air only, no electronic sound',2.2)]
J+=[(f'/v1/text-to-speech/{V["spuds"]}?output_format=mp3_44100_128',{'text':t,'model_id':'eleven_v3','voice_settings':{'stability':q}},f'voice/el/{n}.mp3') for n,t,q in (
    ('goodbye1','[deep, slow, solemn] Goodbye...',1.0),('goodbye2','[very low, deep, calm, warm] Goodbye.',1.0),('goodbye3','[deep, slow, epic movie trailer narrator] Goodbye...',.5))]
with cf.ThreadPoolExecutor(3) as ex:
    for r in ex.map(lambda j:post(*j),J): print(*r)
