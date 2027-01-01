import pathlib, subprocess, json, tempfile
repo=pathlib.Path('/workspace/shalimar')
pwsh=str(pathlib.Path.home()/'.pwsh/pwsh')
results=[]
with tempfile.TemporaryDirectory(prefix='architecture-judge-') as temporary:
    app=pathlib.Path(temporary)/'app'; app.mkdir()
    for file in ['Shared/main.tsx','Shared/root.tsx','Shared/pages.ts','Shared/mutations.ts','Shared/runtime/index.ts','Features/Home/route.tsx','Features/Example/route.tsx','Features/Example/QuoteForm.tsx','Features/Example/QuoteContracts.cs','Features/Home/HomeProps.cs','Features/Example/ExampleProps.cs']:
        p=app/file;p.parent.mkdir(parents=True,exist_ok=True);p.write_text('// fixture')
    routes=app/'Generated/shalimar-routes.g.ts';routes.parent.mkdir();routes.write_text("rootRoute('Shared/root.tsx', [])")
    manifest=app/'wwwroot/dist/.vite/manifest.json';manifest.parent.mkdir(parents=True);manifest.write_text(json.dumps({'Shared/main.tsx':{'file':'assets/main.js'}}))
    def check(name,expected,built=False):
        args=[pwsh,'-NoLogo','-NoProfile','-File',str(repo/'scripts/assert-application-layout.ps1'),'-ApplicationPath',str(app)]
        if built:args+=['-Built']
        p=subprocess.run(args,capture_output=True,text=True)
        results.append(dict(name=name,expected=expected,exit=p.returncode,output=p.stdout+p.stderr))
        assert (p.returncode==0)==expected,results[-1]
    check('valid-unbuilt-layout',True)
    check('valid-built-layout',True,True)
    (app/'Client').mkdir();check('legacy-client-directory',False);(app/'Client').rmdir()
    routes.write_text("rootRoute('Client/root.tsx', [])");check('legacy-route-root',False);routes.write_text("rootRoute('Shared/root.tsx', [])")
    manifest.write_text(json.dumps({'Client/main.tsx':{'file':'assets/main.js'}}));check('legacy-only-manifest',False,True)
    manifest.write_text(json.dumps({'Shared/main.tsx':{'file':'assets/main.js'},'Client/main.tsx':{'file':'assets/old.js'}}));check('mixed-legacy-manifest',False,True)
    fake=pathlib.Path(temporary)/'repo'
    for app_path in ['src/Shalimar.Templates/templates/shalimar','samples/Shalimar.Crm']:(fake/app_path).mkdir(parents=True)
    def architecture(name,expected):
        p=subprocess.run(['bash',str(repo/'scripts/verify-architecture.sh'),str(fake)],capture_output=True,text=True)
        results.append(dict(name=name,expected=expected,exit=p.returncode,output=p.stdout+p.stderr));assert (p.returncode==0)==expected,results[-1]
    architecture('clean-source-layout',True)
    bad=fake/'samples/Shalimar.Crm/Features/Contacts/Client';bad.mkdir(parents=True);architecture('nested-client-directory',False);bad.rmdir()
    bad=fake/'samples/Shalimar.Crm/Shared/views';bad.mkdir(parents=True);architecture('central-shared-views',False);bad.rmdir()
    bad=fake/'src/Shalimar.Templates/templates/shalimar/Shared/forms.tsx';bad.parent.mkdir(parents=True,exist_ok=True);bad.write_text('// centralized forms');architecture('central-shared-forms',False)
pathlib.Path('/workspace/repair-evidence/layout-guard-results.json').write_text(json.dumps(results,indent=2))
print(f'{len(results)} architecture/layout guard checks passed')
