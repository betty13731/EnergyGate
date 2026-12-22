<?php

class PeriodController extends TNA_Controller_Controller
{
    protected $_model;

    //public function init()
    //{
        /* Initialize action controller here */
    //}

    public function listAction()
    {
	$this->view->headTitle('Выбор периода');
        $act = 'power';
	      $rurl = $this->_getParam('rurl');
       
        if (!isset($rurl)) {
            $rurl = 'device';
        }
        $elv = $this->_getParam('elv');
        //if ($rurl == 'index') { $act = 'index'; }
	$id  = $this->_getParam('id');
        $model = $this->_getModel();
        $result = $model->fetchEntries();
	//$result[] = 1;

	$paginator = Zend_Paginator::factory($result);
	$paginator->setCurrentPageNumber($this->_getParam('page'));
        $paginator->setItemCountPerPage(80);

	//Zend_Debug::dump($paginator,"pages");
        $items = array();
        foreach ($paginator as $entry){
          $items[] = '<a href="'.$this->view->url(array('controller'=>$rurl,'action'=>$act,'id'=>$id,'dts'=>$this->view->escape(date('Y-m-01',strtotime($entry)) ),'elv'=>$elv), 'default', true).'">'.$this->view->ruMonth(date("m",strtotime($entry)))." ".date("Y",strtotime($entry)).'</a>'; 
        }
	//Zend_Debug::dump($item,"gggg");
        $this->view->items = $items;
        $this->view->paginator = $paginator;

        //$this->view->entries = $model->fetchEntries();
    }
public function listzoneAction()
    {
	$this->view->headTitle('Выбор периода');
        $act = 'list';
	      $rurl = $this->_getParam('rurl');
        if (!isset($rurl)) {
            $rurl = 'zone';
        }
        $model = $this->_getModel();
        $result = $model->fetchEntries();
	//$result[] = 1;

	$paginator = Zend_Paginator::factory($result);
	$paginator->setCurrentPageNumber($this->_getParam('page'));
        $paginator->setItemCountPerPage(80);

	//Zend_Debug::dump($paginator,"pages");
        $items = array();
        foreach ($paginator as $entry){
          $items[] = '<a href="'.$this->view->url(array('controller'=>$rurl,'action'=>$act,'dts'=>$this->view->escape(date('Y-m-01',strtotime($entry)) ),'elv'=>$elv), 'default', true).'">'.$this->view->ruMonth(date("m",strtotime($entry)))." ".date("Y",strtotime($entry)).'</a>'; 
        }
	//Zend_Debug::dump($item,"gggg");
        $this->view->items = $items;
        $this->view->paginator = $paginator;
        $this->render('list');

        //$this->view->entries = $model->fetchEntries();
    }
    protected function _getModel()
    {
        if (null === $this->_model) {
            require_once APPLICATION_PATH . '/models/Period.php';
            $this->_model = new Model_Period();
        }
        return $this->_model;
    }


}
