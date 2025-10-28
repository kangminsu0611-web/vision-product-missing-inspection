FA팀 Git 브랜치 전략 가이드 (GitHub Flow)
FA팀 비전 검사 시스템 프로젝트는 코드의 안정성을 유지하고 빠르고 체계적인 협업을 위해 GitHub Flow 전략을 따른다. 
팀원들은 아래 규칙과 흐름을 숙지하고 지켜주시기 바람


- 5가지 원칙
main 브랜치는 항상 배포 가능한 상태여야 함 → main 브랜치에 바로 push 금지!

모든 작업(기능 개발, 버그 수정 등)은 main에서 새로 만든 브랜치에서 시작

브랜치 이름은 작업 내용을 명확하게 표현해야 함 (ex. inspection/pattern 등)

작업 내용은 수시로 원격 저장소에 push하여 팀원들과 공유

main으로의 병합(Merge)은 반드시 Pull Request(PR)를 통한 코드 리뷰를 거쳐야 함


개발 흐름
새로운 기능을 개발하는 전체 과정을 안내

1. 작업 시작하기
새로운 작업을 시작하기 전, 항상 main 브랜치를 최신 상태로 만듦

# 1. main 브랜치로 이동
git switch main

# 2. 원격 저장소의 최신 코드를 가져오기
git pull origin main

# 3. 새로운 작업 브랜치 생성 및 이동 (브랜치 이름은 규칙 참고)
git switch -c feature/user-login


2. 개발 진행하기
기능 개발을 진행하며, 의미 있는 단위로 커밋하고 원격 저장소에 푸시

#  코드 작업 
git add .
git commit -m "feat: 사용자 로그인 UI 구현"

# 원격 저장소에 push하여 팀원들과 진행 상황 공유
git push origin feature/user-login


3. 최신 코드 반영하기
자신이 작업하는 동안 다른 팀원의 코드가 main에 반영되었다면 내 작업 브랜치에 최신 main의 내용을 가져와야 함
(내 작업을 PR 올리기 전에 꼭 실행)

# 내 main 브랜치에 반영
git switch main
git merge origin/main

# 내 작업 브랜치에서 실행
git switch 내 작업 브랜치명
git merge origin/main


# 만약 충돌(Conflict)이 발생하면 충돌을 해결한 후 다시 커밋
4. 작업 완료 및 코드 리뷰 요청 (Pull Request)
기능 개발이 완료되면, GitHub에서 Pull Request를 생성하여 코드 리뷰를 요청함

PR 제목은 작업 내용을 요약해서 작성 (예: feat: 사용자 로그인 기능 추가)

PR 내용에는 어떤 작업을 왜 했는지 상세히 기술 (아래 템플릿 참고)

Reviewers에 최소 1명 이상의 팀원을 지정

5. 병합 및 정리
코드 리뷰가 완료되고 승인을 받으면 PR을 main 브랜치에 병합
병합이 완료된 작업 브랜치는 삭제하여 저장소를 깔끔하게 유지

GitHub에서 "Merge pull request" 버튼을 클릭

"Delete branch" 버튼을 눌러 원격 브랜치를 삭제

내 컴퓨터에서도 아래 명령어로 로컬 브랜치를 삭제

git switch main
git branch -d feature/user-login



-브랜치 및 커밋 규칙

# 브랜치 이름 규칙
브랜치 이름은 타입/작업-내용 형식으로 작성한다.

feature/: 새로운 기능 개발 (예: feature/user-login)

fix/: 버그 수정 (예: fix/header-style-bug)

docs/: 문서 수정 (예: docs/update-readme)

refactor/: 코드 리팩토링 (예: refactor/api-service-logic)


# 커밋 메시지 규칙
커밋 메시지는 타입: 제목 형식으로 작성하여 어떤 종류의 작업인지 명확히 알 수 있도록 한다.

feat: 새로운 기능 추가

fix: 버그 수정

docs: 문서 변경

style: 코드 스타일 변경 (포맷팅, 세미콜론 등)

refactor: 코드 리팩토링

test: 테스트 코드 추가 또는 수정

좋은 예시:

feat: 사용자 로그인 API 엔드포인트 추가
fix: 로그인 시 비밀번호 오류 수정



-Pull Request (PR) 템플릿
PR을 작성할 때 아래 템플릿을 복사해서 사용하면 리뷰어가 작업 내용을 이해하기 훨씬 쉬워진다.


##  작업 내용

- 여기에 이 PR에서 어떤 작업을 했는지 명확하게 요약해서 적는다.
- (예: 사용자 로그인, 회원가입 UI 및 API 기능 구현)

##  작업 이유

- 이 작업이 왜 필요했는지 배경을 설명
- (예: 기획서의 사용자 인증 요구사항을 만족시키기 위함)

##  스크린샷 (선택 사항)

- UI 변경사항이 있다면 스크린샷을 첨부해서 리뷰어가 쉽게 확인할 수 있게 함

##  기타 사항

- 리뷰어가 특별히 신경 써서 봐줬으면 하는 부분이나 논의가 필요한 내용이 있다면 적는다.