"""One maintained 92-byte profile -> compiled decoder and readable inventory.
No JSON expressions are executed. Only explicitly supported scalar/word encodings.
"""
from pathlib import Path
import hashlib, json, math, sys

ROOT = Path(__file__).resolve().parents[1]
PATH = ROOT / 'profiles/B5252S-92.json'

def load(path=PATH):
    data=json.loads(path.read_text(encoding='utf-8'))
    validate(data)
    return data

def validate(p):
    assert p['schema_version']==1 and p['frame_length']==92
    assert [f['index'] for f in p['fields']]==list(range(92)), 'Exactly 92 unique, ordered fields required'
    ids=set()
    roles={}
    for x in p['parameters']:
        assert x['id'] not in ids;ids.add(x['id'])
        assert x['encoding'] in ('u8','s8','u16_be','s16_be','u16_high_only')
        indices=x['indices'];assert len(indices)==(2 if x['encoding'] in ('u16_be','s16_be') else 1)
        assert len(set(indices))==len(indices) and all(type(i) is int and 0<=i<92 for i in indices)
        if x['encoding']=='u16_high_only':
            assert x['missing_low_byte'] is True and x['low_byte_index'] is None
            assert x['conversion'] is None, 'Incomplete internal words must not silently become full-word values'
        if x['conversion']:
            assert x['display']=='engineering'
            assert all(type(x['conversion'][k]) in (int,float) and math.isfinite(x['conversion'][k]) for k in ('factor','offset'))
            assert x['format'] in ('F0','F1','F2')
        else:assert x['display']=='raw'
        if x.get('bit_labels') or x.get('value_labels'):
            assert x['encoding']=='u8' and x['display']=='raw'
            assert not (x.get('bit_labels') and x.get('value_labels'))
        for bit in x.get('bit_labels',[]):
            assert bit['mask'] in (1,2,4,8,16,32,64,128) and bit['name']
            assert ('on' in bit)==('off' in bit)
        if x.get('display_group')=='engine_state':
            assert x.get('bit_labels') or x.get('value_labels')
        for key,label in x.get('value_labels',{}).items():
            assert 0<=int(key)<=255 and label
        assert x['source_refs'] and all(s in p['sources'] for s in x['source_refs'])
        for i in indices:roles.setdefault(i,[]).append(x['id'])
    for f in p['fields']:
        assert 0<=int(f['address'],16)<=65535 and f['name']
        assert sorted(f['parameter_ids'])==sorted(roles.get(f['index'],[]))
        assert all(s in p['sources'] for s in f['source_refs'])
    seen=set()
    for x in p['dtc']:
        assert 56<=x['stored_index']<=63 and x['condition_index']==x['stored_index']+8
        assert x['mask'] in (1,2,4,8,16,32,64,128)
        key=(x['stored_index'],x['mask']);assert key not in seen;seen.add(key)
    for x in p['substitutions']:
        assert 0<=x['index']<92 and (x['stored'],x['mask']) in seen and x['condition']==x['stored']+8

def read_raw(x,payload):
    if len(payload)!=92:raise ValueError('Complete 92-byte payload required')
    v=payload[x['indices'][0]]
    if x['encoding'] in ('u16_be','s16_be'):
        v=256*v+payload[x['indices'][1]]
        if x['encoding']=='s16_be' and v>=32768:v-=65536
    elif x['encoding']=='s8' and v>=128:v-=256
    return v

def value(x,payload):
    v=read_raw(x,payload);c=x['conversion']
    return v*c['factor']+c['offset'] if c else v

def cs(s):return json.dumps(s,ensure_ascii=False)
def expression(x):
    a='p[%d]'%x['indices'][0]
    if x['encoding'] in ('u16_be','s16_be'):
        a='(256*%s+p[%d])'%(a,x['indices'][1])
        if x['encoding']=='s16_be':a='(%s<32768?%s:%s-65536)'%(a,a,a)
    elif x['encoding']=='s8':a='(%s<128?%s:%s-256)'%(a,a,a)
    if x['conversion']:
        c=x['conversion'];a='(%s*%s+%s)'%(a,repr(float(c['factor'])),repr(float(c['offset'])))
    return a

def generate():
    p=load();sha=hashlib.sha256(PATH.read_bytes()).hexdigest()
    lines=['// GENERATED from profiles/B5252S-92.json by tools/byte_profile.py. DO NOT EDIT.',
           'using System; using System.Text; using System.IO; using System.Reflection;',
           'namespace Fenix52 {', 'public static partial class LiveEngineering {',
           'public const string Revision='+cs(p['units_revision'])+';',
           'private static readonly Field[] fields={']
    for x in p['parameters']:
        if x['display']=='engineering':
            lines.append('new Field(%s,%s,%s,%s,%d,p=>%s),'%(cs(x['name']),cs(x['unit']),cs(x['conversion']['expression']),cs(x['format']),x['substitution_index'],expression(x)))
    lines+=['}; }','public static partial class LiveProfile407 {',
            'public const string Revision="407B-profile-"+LiveByteProfile.Revision;',
            'public const string RomSha256='+cs(p['rom']['sha256'])+';',
            'public const int LambdaThreshold=%d, TpsFallback=%d;'%(p['constants']['lambda_threshold'],p['constants']['tps_fallback']),
            'private static readonly int[] addresses={'+','.join('0x'+f['address'] for f in p['fields'])+'};',
            'private static readonly int[,] dtc={']
    for row in range(8):
        codes=[next((x['code'] for x in p['dtc'] if x['stored_index']==56+row and x['mask']==1<<bit),0) for bit in range(8)]
        lines.append('{'+','.join(map(str,codes))+'},')
    lines+=['};','public static bool Substituted(byte[] payload,int index) { Validate(payload); switch(index) {']
    for x in p['substitutions']:
        lines.append('case %d: return (payload[%d]&payload[%d]&%d)!=0;'%(x['index'],x['stored'],x['condition'],x['mask']))
    lines+=['default:return false; } }','}', 'public static class LiveByteProfile {',
            'public const string Id='+cs(p['id'])+', Revision='+cs(p['revision'])+', Sha256='+cs(sha)+', DisplayName='+cs(p['display_name'])+';',
            'private static readonly string[] names={'+','.join(cs(f['name']) for f in p['fields'])+'};',
            'public static string Name(int index) { if(index<0||index>=92)throw new ArgumentOutOfRangeException("index");return names[index]; }',
            'public static string Metadata() { return "byte_profile="+Id+"; byte_profile_revision="+Revision+"; byte_profile_sha256="+Sha256; }',
            'public static string Json() { using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Fenix52.ByteProfile")) { if(s==null)throw new InvalidOperationException("Missing byte profile resource");using(var r=new StreamReader(s,Encoding.UTF8))return r.ReadToEnd(); } }',
            'private sealed class Readout { public string Name,Kind,Bytes;public bool EngineState;public Func<byte[],int> Read;public Func<int,string> Label;public Readout(string name,string kind,string bytes,Func<byte[],int> read,Func<int,string> label,bool engineState) { Name=name;Kind=kind;Bytes=bytes;Read=read;Label=label;EngineState=engineState; } }',
            'private static readonly Readout[] readouts={']
    for x in p['parameters']:
        if x['display']=='raw':
            kind='raw16' if x['encoding'] in ('u16_be','s16_be') else ('raw · старший байт' if x['encoding']=='u16_high_only' else 'raw')
            label='null'
            if x.get('bit_labels'):
                label='v=>'+('+'+cs(' · ')+'+').join('((v&%d)!=0?%s:%s)'%(b['mask'],cs(b.get('on',b['name']+' ВКЛ')),cs(b.get('off',b['name']+' ВЫКЛ'))) for b in x['bit_labels'])
            elif x.get('value_labels'):
                label='v=>'+''.join('v==%s?%s:'%(k,cs(v)) for k,v in x['value_labels'].items())+cs('состояние '+ 'не расшифровано')
            lines.append('new Readout(%s,%s,%s,p=>%s,%s,%s),'%(cs(x['name']),cs(kind),cs(','.join(map(str,x['indices']))),expression(x),label,str(x.get('display_group')=='engine_state').lower()))
    lines+=['};','public static int ReadRaw(string id,byte[] payload) { LiveProfile407.Validate(payload);var p=payload;switch(id) {']
    for x in p['parameters']:
        raw=dict(x);raw['conversion']=None
        lines.append('case %s:return %s;'%(cs(x['id']),expression(raw)))
    lines+=['default:throw new ArgumentException("Unknown parameter", "id"); } }',
            'public static string Describe(byte[] payload) { LiveProfile407.Validate(payload);var b=new StringBuilder(); b.AppendLine("УПРАВЛЕНИЕ И СОСТОЯНИЯ");b.AppendLine();',
            'foreach(var f in readouts) { if(f.EngineState)continue;int v=f.Read(payload);b.AppendLine(f.Name.PadRight(38)+"  "+(f.Label==null?"":f.Label(v)+" · ")+f.Kind+" "+v+"  ["+f.Bytes+"]"); } return b.ToString(); }',
            'public static string DescribeStates(byte[] payload) { LiveProfile407.Validate(payload);var b=new StringBuilder("СОСТОЯНИЕ ДВИГАТЕЛЯ\\r\\n\\r\\n");foreach(var f in readouts) { if(!f.EngineState)continue;int v=f.Read(payload);b.AppendLine(f.Name.PadRight(22)+"   "+f.Label(v)+" ["+v+"]"); } return b.ToString(); }',
            'public static int[] RawValues(byte[] payload) { LiveProfile407.Validate(payload);var result=new int[readouts.Length];for(int i=0;i<result.Length;i++)result[i]=readouts[i].Read(payload);return result; }',
            '} }']
    lines=lines[:-1]
    lines+=['public static double ReadValue(string id,byte[] payload) { LiveProfile407.Validate(payload);var p=payload;switch(id) {']
    for x in p['parameters']:lines.append('case %s:return %s;'%(cs(x['id']),expression(x)))
    lines+=['default:throw new ArgumentException("Unknown parameter", "id"); } }',
            'public static bool IsSubstituted(string id,byte[] p) { LiveProfile407.Validate(p);switch(id) {']
    for x in p['parameters']:
        if x.get('substitution_index',-1)>=0:lines.append('case %s:return LiveProfile407.Substituted(p,%d);'%(cs(x['id']),x['substitution_index']))
    lines+=['default:return false; } }','public static string Display(string id,byte[] p) { LiveProfile407.Validate(p);int v=ReadRaw(id,p);switch(id) {']
    for x in p['parameters']:
        if x.get('bit_labels'):
            display=('+'+cs(' · ')+'+').join('((v&%d)!=0?%s:%s)'%(b['mask'],cs(b.get('on',b['name']+' ВКЛ')),cs(b.get('off',b['name']+' ВЫКЛ'))) for b in x['bit_labels'])
        elif x.get('value_labels'):
            display=''.join('v==%s?%s:'%(k,cs(v)) for k,v in x['value_labels'].items())+cs('Неизвестное состояние · ')+ '+v'
        elif x['conversion']:
            display='ReadValue(id,p).ToString(%s,System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))+%s'%(cs(x['format']),cs(' '+x['unit']))
        else:display='v.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · RAW"'
        lines.append('case %s:return %s;'%(cs(x['id']),display))
    lines+=['default:throw new ArgumentException("Unknown parameter", "id"); } }','} }']
    lines=lines[:-1]
    lines+=['public static string DisplayBit(string id,int mask,byte[] p) { LiveProfile407.Validate(p);int v=ReadRaw(id,p);switch(id) {']
    for x in p['parameters']:
        if not x.get('bit_labels'):continue
        lines.append('case %s:switch(mask) {'%cs(x['id']))
        for bit in x['bit_labels']:
            lines.append('case %d:return (v&%d)!=0?%s:%s;'%(bit['mask'],bit['mask'],cs(bit.get('on',bit['name']+' ВКЛ')),cs(bit.get('off',bit['name']+' ВЫКЛ'))))
        lines.append('default:throw new ArgumentException("Unknown bit", "mask");}')
    lines+=['default:throw new ArgumentException("Unknown bit field", "id"); } }','} }']
    target=ROOT/'src/LiveByteProfile.Generated.cs'
    target.write_text('\n'.join(lines)+'\n',encoding='utf-8-sig')
    text=[p['display_name']+' / '+p['id']+' / '+p['revision'],
          'Главный редактируемый источник: B5252S-92.json. Индексы от0.',
          'Составные параметры описаны отдельно; соседство байтов не означает объединение.', '', 'ПАРАМЕТРЫ']
    for x in p['parameters']:
        c=x['conversion'];text.append('%s | байты %s | %s | %s'%(x['name'],','.join(map(str,x['indices'])),x['encoding'],c['expression']+' '+x['unit'] if c else 'RAW'))
        for k,v in x.get('value_labels',{}).items():text.append('  '+k+' = '+v)
        for bit in x.get('bit_labels',[]):text.append('  mask%02X = %s'%(bit['mask'],bit['name']))
        if x['encoding']=='u16_high_only':text.append('  Младший байт в потоке отсутствует.')
        if x.get('storage_path'):
            path=x['storage_path']
            text.append('  Адреса high/low: bank1 '+ '/'.join(path['producer_word'])+' -> shared '+ '/'.join(path['shared_word'])+' -> bank0 '+ '/'.join(path['uart_word']))
    text+=['','ВСЕ 92 БАЙТА']
    for f in p['fields']:text.append('%02d | %s | %s | %s | %s'%(f['index'],f['address'],f['name'],f['meaning_status'],','.join(f['parameter_ids'])))
    (PATH.parent/'B5252S-92.txt').write_text('\n'.join(text)+'\n',encoding='utf-8')
    print('Profile',p['revision'],'92 fields;',len(p['parameters']),'parameters; SHA256',sha)

if __name__=='__main__':generate()
