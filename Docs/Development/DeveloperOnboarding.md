# 개발자 온보딩

Project Cozy에 처음 합류한 개발자가 거쳐야 할 환경 셋업 단계입니다. 프로젝트 개요는 [README.md](../../README.md) 참조.

## 1. 사전 요구사항

- Unity Hub + **Unity 6000.3.29f1** ([ProjectVersion.txt](../../Project_Cozy/ProjectSettings/ProjectVersion.txt) 참조)
- Git 2.30+
- Git LFS
- 코드 에디터: Visual Studio 또는 Rider
- .NET SDK 9 이상 — C# 포매터 CSharpier를 돌리는 데 필요 (5절)

## 2. 저장소 클론

```bash
git clone https://github.com/UnityElectricThieves-Team/ProjectCCL_8th_Cozy.git
```

## 3. Git LFS 설정 (필수)

각 머신에서 1회만:

```bash
git lfs install
```

이미 클론된 경우 LFS 자산 받기:

```bash
git lfs pull
```

확인:

```bash
git lfs ls-files
```

## 4. UnityYAMLMerge 머지 드라이버 등록 (필수)

`.gitattributes`의 `merge=unityyamlmerge` 설정 동작에 필요. 각 개발자가 1회씩.

> 아래 명령에서 `< ... >`로 감싼 부분은 **본인 환경의 실제 경로로 치환**해야 합니다.

### Windows (PowerShell)

```powershell
git config merge.unityyamlmerge.name "Unity SmartMerge"
git config merge.unityyamlmerge.driver '"<Unity 설치 경로\Editor\Data\Tools\UnityYAMLMerge.exe, 예시: C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Data\Tools\UnityYAMLMerge.exe>" merge -p --force --fallback none %O %B %A %A'
git config merge.unityyamlmerge.recursive binary
```

### macOS

```bash
git config merge.unityyamlmerge.name "Unity SmartMerge"
git config merge.unityyamlmerge.driver '<Unity 설치 경로/Contents/Tools/UnityYAMLMerge, 예시: /Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/Tools/UnityYAMLMerge> merge -p --force --fallback none %O %B %A %A'
git config merge.unityyamlmerge.recursive binary
```

## 5. C# 포맷 검사 훅 설정 (필수)

C# 코드 모양은 포매터 CSharpier가 정하고, 커밋할 때 git 훅이 모양을 검사해 맞지 않으면 커밋을 막습니다. 이유는 [.claude/rules/git.md](../../.claude/rules/git.md)의 "커밋 전 셀프 체크"에 있습니다. 훅은 **Windows(Git Bash) 기준**입니다.

3절(`git lfs install`) 뒤에, 저장소 최상위에서 각 머신 1회만:

```bash
dotnet tool restore
git config core.hooksPath .githooks
```

- `dotnet tool restore`는 `.config/dotnet-tools.json`에 고정한 버전의 CSharpier를 설치합니다.
- `core.hooksPath`를 켜면 `.git/hooks`에 있던 훅(Git LFS 훅 등)은 더는 돌지 않고 `.githooks/`의 훅만 돕니다. 그래서 이 설정은 `git lfs install`보다 뒤에 합니다.
- 커밋이 막히면 안내된 파일을 `dotnet csharpier format <파일>`로 맞춘 뒤 다시 스테이징합니다.
- VS Code를 쓰면 CSharpier 확장을 깔고 저장할 때 포맷되게 해 두면 편합니다(개인 설정).

## 6. 작동 확인

- Unity에서 SampleScene 정상 로드 확인
- 작은 변경 후 `git diff`에 CRLF 노이즈 없는지 확인
