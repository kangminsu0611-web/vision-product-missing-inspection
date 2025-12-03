from database import Base
from sqlalchemy import Column, Integer, String, ForeignKey, JSON, Boolean, DateTime, UniqueConstraint, Float
from sqlalchemy.orm import relationship
from sqlalchemy.sql import func



#####    테이블 생성    #####
# 모델 테이블
class Models(Base):
    __tablename__ = "MODELS"

    model_id = Column(Integer, primary_key=True, index=True)
    model_name = Column(String(50), unique=True, nullable=False, index=True)

    recipes = relationship("Recipes", back_populates="model")
    summaries = relationship("ResultSummaries", back_populates="model")
    parts = relationship("Parts", back_populates="model")
    

# 작업 정보 저장하는 레시피 테이블
class Recipes(Base):
    __tablename__ = "RECIPES"

    recipe_id = Column(Integer, primary_key=True, index=True)
    recipe_name = Column(String(50), nullable=False)

    # FK
    model_id = Column(Integer, ForeignKey("MODELS.model_id"), nullable=False)

    # 관계
    model = relationship("Models", back_populates="recipes")
    inspection_infos = relationship("InspectionInfo", back_populates="recipe")
    inspection_runs = relationship("InspectionRuns", back_populates="recipe")

    __table_args__ = (UniqueConstraint('model_id', 'recipe_name', name='model_recipe_name'),)

# 부품 정보 저장하는 부품 테이블
class Parts(Base):
    __tablename__ = "PARTS"

    part_id = Column(Integer, primary_key=True, index=True)
    part_name = Column(String(50), nullable=False)

    # FK
    model_id = Column(Integer, ForeignKey("MODELS.model_id"), nullable=False)

    # 관계
    model = relationship("Models", back_populates="parts")
    inspection_infos = relationship("InspectionInfo", back_populates="part")

# 검사 별 셋팅 정보값 저장하는 테이블
class InspectionInfo(Base):
    __tablename__ = "INSPECTION_INFO"

    inspection_id = Column(Integer, primary_key=True, index=True)
    inspection_type = Column(String(50), nullable=False)
    inspection_name = Column(String(50), nullable=False)
    camera_id = Column(Integer, nullable=False)
    parameters = Column(JSON, nullable=True)
    template_image_path = Column(String(500), nullable=True)  # 템플릿 이미지 저장 경로

    # FK
    recipe_id = Column(Integer, ForeignKey("RECIPES.recipe_id"), nullable=False)
    part_id = Column(Integer, ForeignKey("PARTS.part_id"), nullable=False, index=True)

    # 관계
    recipe = relationship("Recipes", back_populates="inspection_infos")
    results = relationship("InspectionResults", back_populates="inspection_info")
    part = relationship("Parts", back_populates="inspection_infos")
    rois = relationship("ROISettings", back_populates="inspection_info", cascade="all, delete-orphan")

# 검사 실행 기록을 저장하는 테이블
class InspectionRuns(Base):
    __tablename__ = "INSPECTION_RUNS"

    run_id = Column(Integer, primary_key=True, index=True)
    overall_result = Column(Boolean, nullable=True)
    inspection_time = Column(DateTime, default=func.now(), nullable=True)

    # FK
    recipe_id = Column(Integer, ForeignKey("RECIPES.recipe_id"), nullable=False)

    # 관계
    recipe = relationship("Recipes", back_populates="inspection_runs")
    results = relationship("InspectionResults", back_populates="inspection_run")

# 개별 검사 결과를 저장하는 테이블
class InspectionResults(Base):
    __tablename__ = "INSPECTION_RESULTS"

    single_inspec_id = Column(Integer, primary_key=True, index=True)
    result = Column(Boolean, nullable=True)
    result_time = Column(DateTime, default=func.now(), nullable=True)
    details = Column(JSON, nullable=True)
    
    # FK
    run_id = Column(Integer, ForeignKey("INSPECTION_RUNS.run_id"), nullable=False)
    inspection_id = Column(Integer, ForeignKey("INSPECTION_INFO.inspection_id"), nullable=False)

    # 관계
    inspection_run = relationship("InspectionRuns", back_populates="results")
    inspection_info = relationship("InspectionInfo", back_populates="results")

# 시간 당 불량/합격 갯수 저장하는 테이블
class ResultSummaries(Base):
    __tablename__ = "RESULT_SUMMARIES"

    summary_id = Column(Integer, primary_key=True, index=True)
    hour = Column(DateTime, nullable=False, index=True)
    ok_count = Column(Integer, nullable=False, default=0)
    ng_count = Column(Integer, nullable=False, default=0)

    # FK
    model_id = Column(Integer, ForeignKey("MODELS.model_id"), nullable=False, index=True)

    model = relationship("Models", back_populates="summaries")

    __table_args__ = (
        UniqueConstraint('hour', 'model_id', name='hour_model'), 
    )

# ROI 설정 정보를 저장하는 테이블
class ROISettings(Base):
    __tablename__ = "ROI_SETTINGS"

    roi_id = Column(Integer, primary_key=True, index=True)
    inspection_id = Column(Integer, ForeignKey("INSPECTION_INFO.inspection_id"), nullable=False)
    
    # ROI 좌표 정보
    name = Column(String(100), nullable=False)
    x = Column(Integer, nullable=False)
    y = Column(Integer, nullable=False)
    width = Column(Integer, nullable=False)
    height = Column(Integer, nullable=False)
    
    # 패턴 검사용 설정
    threshold = Column(Float, nullable=True)  # 단일 임계값 (하위호환용)
    ok_min = Column(Float, nullable=True)     # OK 범위 최소값
    ok_max = Column(Float, nullable=True)     # OK 범위 최대값
    
    # RGB 검사용 설정
    rgb_min = Column(Integer, nullable=True)  # RGB 범위 최소값
    rgb_max = Column(Integer, nullable=True)  # RGB 범위 최대값
    
    # 활성화 여부
    is_selected = Column(Boolean, default=True, nullable=False)
    
    # 관계
    inspection_info = relationship("InspectionInfo", back_populates="rois")